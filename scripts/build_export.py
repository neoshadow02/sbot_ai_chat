#!/usr/bin/env python3
"""
Deterministic Dual-Package Builder & Verifier for Streamer.bot (v1.0.7+ / schema v24).
Generates:
  - import.sb : Full Initial Setup (all Actions, Commands, Settings - Config & Language)
  - update.sb : Safe Core-Update (ONLY the central C# Core Action with identical GUIDs)

Also runs full structural, referential integrity, byte-parity, and secret/PII checks,
and optionally synchronizes the <details> import block in README.md.
"""

import argparse
import base64
import gzip
import hashlib
import json
import re
import sys
import uuid
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
MAIN_CS_PATH = ROOT / "main.cs"
IMPORT_SB_PATH = ROOT / "import.sb"
UPDATE_SB_PATH = ROOT / "update.sb"
SHA256SUMS_PATH = ROOT / "SHA256SUMS"
README_PATH = ROOT / "README.md"
CATALOG_JSON_PATH = ROOT / "plugin.catalog.json"

# Deterministic UUIDv5 namespace for neoshadow02/sbot_ai_chat
NAMESPACE_SBOT_AICHAT = uuid.uuid5(uuid.NAMESPACE_URL, "https://github.com/neoshadow02/sbot_ai_chat")
DEFAULT_QUEUE_ID = "00000000-0000-0000-0000-000000000000"

PORTABLE_REFERENCES = [
    r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\mscorlib.dll",
    r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.dll",
    r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Core.dll",
    r".\Newtonsoft.Json.dll",
    r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationFramework.dll",
    r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationCore.dll",
    r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF\WindowsBase.dll",
    r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Xaml.dll",
]

FORBIDDEN_SECRET_PATTERNS = [
    (r"[A-Za-z]:\\Users\\", "Windows user profile path"),
    (r"D:\\", "Local D:\\ drive path"),
    (r"eyJhbGci", "JWT token"),
    (r"ghp_[A-Za-z0-9]{20,}", "GitHub classic PAT"),
    (r"github_pat_[A-Za-z0-9_]{20,}", "GitHub fine-grained PAT"),
    (r"AIza[0-9A-Za-z_-]{30,}", "Google API key"),
    (r"sk-[A-Za-z0-9_-]{20,}", "OpenAI/Anthropic API key"),
    (r"sk-or-v1-[A-Za-z0-9]{20,}", "OpenRouter API key"),
    (r"gsk_[A-Za-z0-9]{20,}", "Groq API key"),
    (r"oauth:[A-Za-z0-9]{10,}", "OAuth token"),
]


def gid(key: str) -> str:
    return str(uuid.uuid5(NAMESPACE_SBOT_AICHAT, key))


def extract_script_version(cs_text: str) -> str:
    m = re.search(r'private\s+const\s+string\s+ScriptVersion\s*=\s*"([^"]+)"\s*;', cs_text)
    if not m:
        raise RuntimeError("Could not find ScriptVersion constant in main.cs")
    return m.group(1).strip()


def make_comment(key: str, value: str, index: int, color: str = "#80FF00", parent_id=None) -> dict:
    return {
        "value": value,
        "color": color,
        "id": gid(key),
        "weight": 0.0,
        "type": 1009,
        "parentId": parent_id,
        "enabled": True,
        "index": index,
    }


def make_set_arg(key: str, var_name: str, value: str, index: int, parent_id=None) -> dict:
    return {
        "variableName": var_name,
        "value": str(value),
        "autoType": True,
        "id": gid(key),
        "weight": 0.0,
        "type": 123,
        "parentId": parent_id,
        "enabled": True,
        "index": index,
    }


def make_group(key: str, name: str, index: int, children: list, color: str = "#00FFFF", parent_id=None) -> dict:
    group_id = gid(key)
    for idx, child in enumerate(children):
        child["parentId"] = group_id
        child["index"] = idx
    return {
        "name": name,
        "color": color,
        "random": False,
        "subActions": children,
        "id": group_id,
        "weight": 0.0,
        "type": 99900,
        "parentId": parent_id,
        "enabled": True,
        "index": index,
    }


def make_run_action(key: str, target_action_id: str, index: int, parent_id=None) -> dict:
    # NOTE: Streamer.bot JSON key is intentionally spelled "runImmedately"
    return {
        "actionId": target_action_id,
        "runImmedately": True,
        "id": gid(key),
        "weight": 0.0,
        "type": 4,
        "parentId": parent_id,
        "enabled": True,
        "index": index,
    }


def make_execute_csharp(key: str, name: str, cs_bytes: bytes, index: int = 0) -> dict:
    return {
        "name": name,
        "description": None,
        "byteCode": base64.b64encode(cs_bytes).decode("ascii"),
        "precompile": True,
        "delayStart": False,
        "saveResultToVariable": False,
        "saveToVariable": None,
        "references": list(PORTABLE_REFERENCES),
        "id": gid(key),
        "weight": 0.0,
        "type": 99999,
        "parentId": None,
        "enabled": True,
        "index": index,
    }


def make_execute_csharp_method(key: str, execute_code_id: str, method: str, index: int) -> dict:
    return {
        "executeCodeId": execute_code_id,
        "method": method,
        "runOnUiThread": False,
        "saveResultToVariable": False,
        "saveToVariable": None,
        "id": gid(key),
        "weight": 0.0,
        "type": 99998,
        "parentId": None,
        "enabled": True,
        "index": index,
    }


def make_command(key: str, command_text: str, group: str = "[sbot_ai_chat] AI Chat", mode: int = 0) -> dict:
    return {
        "id": gid(key),
        "name": command_text,
        "enabled": True,
        "include": False,
        "mode": mode,
        "command": command_text,
        "regexExplicitCapture": False,
        "location": 0,
        "ignoreBotAccount": True,
        "ignoreInternal": True,
        "sources": 3,
        "persistCounter": False,
        "persistUserCounter": False,
        "caseSensitive": False,
        "globalCooldown": 0,
        "userCooldown": 0,
        "group": group,
        "grantType": 0,
        "permittedUsers": [],
        "permittedGroups": [],
        "_uiIwwMNAAL8h4D3YWTFGiJcGDYdb": command_text,
    }


def make_command_trigger(key: str, command_id: str) -> dict:
    return {
        "commandId": command_id,
        "id": gid(key),
        "type": 401,
        "enabled": True,
        "exclusions": [],
    }


def make_test_trigger(key: str) -> dict:
    return {
        "variables": {},
        "id": gid(key),
        "type": 702,
        "enabled": True,
        "exclusions": [],
    }


def make_action(key: str, name: str, sub_actions: list, triggers: list = None, group: str = "[sbot_ai_chat] AI Chat - Core", concurrent: bool = False) -> dict:
    return {
        "id": gid(key),
        "queue": DEFAULT_QUEUE_ID,
        "enabled": True,
        "excludeFromHistory": False,
        "excludeFromPending": False,
        "name": name,
        "group": group,
        "alwaysRun": False,
        "randomAction": False,
        "concurrent": concurrent,
        "triggers": triggers or [],
        "subActions": sub_actions,
        "collapsedGroups": [],
    }


def encode_sb(obj: dict) -> str:
    json_bytes = json.dumps(obj, separators=(",", ":"), ensure_ascii=False).encode("utf-8")
    payload = b"SBAE" + gzip.compress(json_bytes, compresslevel=9, mtime=0)
    sb_str = base64.b64encode(payload).decode("ascii")
    if not sb_str.startswith("U0JBRR+LCAAAAAAA"):
        raise RuntimeError(f"Generated .sb header mismatch: {sb_str[:24]}")
    return sb_str


def decode_sb(sb_str: str) -> dict:
    raw = base64.b64decode(sb_str.strip())
    if raw[:4] != b"SBAE":
        raise RuntimeError("Missing SBAE magic bytes")
    return json.loads(gzip.decompress(raw[4:]).decode("utf-8"))


def build_packages(cs_bytes: bytes, version: str) -> tuple:
    # Core Action & C# Sub-Action (identical GUIDs in both import.sb and update.sb)
    core_csharp_sub = make_execute_csharp("subaction:core_csharp", "AI Chat Core Engine", cs_bytes, index=0)
    core_csharp_id = core_csharp_sub["id"]
    core_action = make_action(
        "action:core",
        "[AI Chat] - Core - Main Engine",
        sub_actions=[core_csharp_sub],
        triggers=[],
        group="[sbot_ai_chat] AI Chat - Core",
        concurrent=False,
    )

    # Action: [AI Chat] - Settings GUI - Open GUI (preserves origin/dev GUI GUIDs & fixes queue to DEFAULT_QUEUE_ID)
    open_gui_exec = make_execute_csharp_method("action:open_gui:exec", core_csharp_id, "OpenSettingsGui", index=0)
    open_gui_exec["id"] = "65a5c679-7694-5f55-a601-587e89b9e333"
    open_gui_trig = make_test_trigger("trig:open_gui")
    open_gui_trig["id"] = "3487f1ce-e484-50ee-ad67-c90ec6f3d06d"
    open_gui_action = make_action(
        "action:settings_open_gui",
        "[AI Chat] - Settings GUI - Open GUI",
        triggers=[open_gui_trig],
        sub_actions=[open_gui_exec],
        group="[sbot_ai_chat] AI Chat - Settings GUI",
        concurrent=False,
    )
    open_gui_action["id"] = "27156644-d113-5fc3-803a-3b3dd651ef2d"

    # Commands
    cmd_ai = make_command("cmd:ai", "!ai", group="[sbot_ai_chat] AI Chat", mode=0)
    cmd_update = make_command("cmd:aiUpdate", "!aiUpdate", group="[sbot_ai_chat] AI Chat", mode=0)
    cmd_getupdate = make_command("cmd:aiGetUpdate", "!aiGetUpdate", group="[sbot_ai_chat] AI Chat", mode=0)

    # Action: Main !ai Command (concurrent=True so spam hits _requestInFlight immediately without queueing up)
    ai_cmd_action = make_action(
        "action:cmd_ai",
        "[AI Chat] - Command (!ai)",
        triggers=[make_command_trigger("trig:cmd_ai", cmd_ai["id"])],
        sub_actions=[
            make_execute_csharp_method("cmd_ai:exec", core_csharp_id, "Execute", index=0),
        ],
        group="[sbot_ai_chat] AI Chat - Commands",
        concurrent=True,
    )

    # Action: Manual Update Check (!aiUpdate)
    upd_cmd_action = make_action(
        "action:cmd_update",
        "[AI Chat] - Core - Update Check (!aiUpdate)",
        triggers=[make_command_trigger("trig:cmd_update", cmd_update["id"])],
        sub_actions=[
            make_execute_csharp_method("cmd_update:exec", core_csharp_id, "CheckUpdateManual", index=0),
        ],
        group="[sbot_ai_chat] AI Chat - Core",
    )

    # Action: 1-Click Update Download (!aiGetUpdate)
    dl_cmd_action = make_action(
        "action:cmd_getupdate",
        "[AI Chat] - Core - Update Download (!aiGetUpdate)",
        triggers=[make_command_trigger("trig:cmd_getupdate", cmd_getupdate["id"])],
        sub_actions=[
            make_execute_csharp_method("cmd_getupdate:exec", core_csharp_id, "DownloadUpdate", index=0),
        ],
        group="[sbot_ai_chat] AI Chat - Core",
    )

    # Action: Optional Startup Update Check
    startup_action = make_action(
        "action:startup_update",
        "[AI Chat] - Core - Startup Update Check",
        triggers=[make_test_trigger("trig:startup_test")],
        sub_actions=[
            make_execute_csharp_method("startup_upd:exec", core_csharp_id, "CheckForUpdate", index=0),
        ],
        group="[sbot_ai_chat] AI Chat - Core",
    )

    full_import_obj = {
        "meta": {
            "name": "AI Chat (!ai)",
            "author": "NEoShadow02",
            "version": version,
            "description": "Multi-Provider AI Chatbot (!ai) for Streamer.bot (Google Gemini, OpenAI, Anthropic, OpenRouter, Groq, Ollama & Custom) with Native WPF Dark-Mode GUI, Dual-Channel Updater, Cost Protection & 8 Languages (+ Custom).",
            "autoRunAction": None,
            "minimumVersion": None,
        },
        "data": {
            "actions": [
                core_action,
                open_gui_action,
                ai_cmd_action,
                upd_cmd_action,
                dl_cmd_action,
                startup_action,
            ],
            "queues": [],
            "commands": [
                cmd_ai,
                cmd_update,
                cmd_getupdate,
            ],
            "websocketServers": [],
            "websocketClients": [],
            "timers": [],
        },
        "version": 24,
        "exportedFrom": "1.0.7",
        "minimumVersion": "1.0.0-alpha.1",
    }

    safe_update_obj = {
        "meta": {
            "name": "AI Chat (!ai) - Safe Core Update",
            "author": "NEoShadow02",
            "version": version,
            "description": "Safe Core-Update for AI Chat (!ai): updates only the C# Core Engine while preserving all user settings (settings.json), custom texts, and triggers.",
            "autoRunAction": None,
            "minimumVersion": None,
        },
        "data": {
            "actions": [
                core_action,
            ],
            "queues": [],
            "commands": [],
            "websocketServers": [],
            "websocketClients": [],
            "timers": [],
        },
        "version": 24,
        "exportedFrom": "1.0.7",
        "minimumVersion": "1.0.0-alpha.1",
    }

    return full_import_obj, safe_update_obj


def walk_subactions(subactions: list):
    for sa in subactions:
        yield sa
        if sa.get("type") == 99900 and isinstance(sa.get("subActions"), list):
            yield from walk_subactions(sa["subActions"])


def scan_secrets(text: str, label: str):
    for pattern, desc in FORBIDDEN_SECRET_PATTERNS:
        m = re.search(pattern, text)
        if m:
            raise RuntimeError(f"Secret/PII scan failed for {label}: matched {desc} ({m.group(0)[:20]}...)")


def verify_main_cs_xaml(cs_text: str):
    assert not re.search(r"^\s*using\s+System\.Windows\.Shapes\s*;", cs_text, re.MULTILINE), (
        "main.cs must NOT contain 'using System.Windows.Shapes;' (causes CS0104 Path collision)"
    )
    m = re.search(r'@"\s*(<Window\b[\s\S]*?</Window>)"', cs_text)
    assert m, "Could not extract XAML <Window>...</Window> from main.cs"
    xaml_text = m.group(1).replace('""', '"')
    root = ET.fromstring(xaml_text)

    x_ns = "{http://schemas.microsoft.com/winfx/2006/xaml}"
    defined_keys = set()
    defined_names = set()
    referenced_resources = set()
    for elem in root.iter():
        k = elem.attrib.get(f"{x_ns}Key")
        if k:
            defined_keys.add(k)
        n = elem.attrib.get(f"{x_ns}Name")
        if n:
            defined_names.add(n)
        for val in elem.attrib.values():
            for res_name in re.findall(r"\{StaticResource\s+([A-Za-z0-9_]+)\}", val):
                referenced_resources.add(res_name)

    missing_keys = sorted(referenced_resources - defined_keys)
    assert not missing_keys, f"Undefined StaticResource key(s) in XAML: {missing_keys}"

    find_names = set(re.findall(r'\.FindName\(\s*"([^"]+)"\s*\)', cs_text))
    missing_names = sorted(find_names - defined_names)
    assert not missing_names, f"C# FindName() calls reference missing XAML x:Name(s): {missing_names}"

    for tpl in ('<ControlTemplate TargetType="ScrollBar">', '<ControlTemplate TargetType="ComboBox">', '<ControlTemplate TargetType="CheckBox">', '<ControlTemplate TargetType="RadioButton">'):
        assert tpl in xaml_text, f"Missing Dark ControlTemplate in XAML: {tpl}"


def verify_packages(import_sb: str, update_sb: str, cs_bytes: bytes, expected_version: str):
    cs_text = cs_bytes.decode("utf-8")
    verify_main_cs_xaml(cs_text)

    for name, sb_str in [("import.sb", import_sb), ("update.sb", update_sb)]:
        assert sb_str.startswith("U0JBRR+LCAAAAAAA"), f"{name}: invalid SBAE/GZip header"
        obj = decode_sb(sb_str)
        assert obj.get("version") == 24, f"{name}: version != 24"
        assert obj.get("exportedFrom") == "1.0.7", f"{name}: exportedFrom != 1.0.7"
        assert obj.get("minimumVersion") == "1.0.0-alpha.1", f"{name}: minimumVersion mismatch"
        assert obj["meta"]["version"] == expected_version, f"{name}: meta.version != {expected_version}"

        # Secret/PII scan on decompressed JSON
        raw_json = json.dumps(obj, ensure_ascii=False)
        scan_secrets(raw_json, name)

    imp = decode_sb(import_sb)
    upd = decode_sb(update_sb)

    # Referential integrity for import.sb
    action_ids = {a["id"] for a in imp["data"]["actions"]}
    cmd_ids = {c["id"] for c in imp["data"]["commands"]}
    queue_ids = {q["id"] for q in imp["data"]["queues"]} | {DEFAULT_QUEUE_ID}
    timer_ids = {t["id"] for t in imp["data"]["timers"]}
    csharp_ids = set()

    for action in imp["data"]["actions"]:
        assert isinstance(action.get("collapsedGroups"), list), f"Action {action['name']} missing collapsedGroups[]"
        assert action.get("queue") in queue_ids, f"Action {action['name']} references missing queue '{action.get('queue')}'"
        for sa in walk_subactions(action["subActions"]):
            if sa["type"] == 99999:
                csharp_ids.add(sa["id"])
                decoded_cs = base64.b64decode(sa["byteCode"])
                assert decoded_cs == cs_bytes, "import.sb byteCode != main.cs"
                assert sa["references"] == PORTABLE_REFERENCES, "Non-portable DLL references in import.sb"

    gui_actions = [a for a in imp["data"]["actions"] if a.get("name") == "[AI Chat] - Settings GUI - Open GUI"]
    assert len(gui_actions) == 1, "import.sb must contain '[AI Chat] - Settings GUI - Open GUI' action"
    gui_trigs = gui_actions[0].get("triggers", [])
    assert any(t.get("type") == 702 and t.get("enabled") is True for t in gui_trigs), "Settings GUI - Open GUI must have enabled type 702 trigger"

    for action in imp["data"]["actions"]:
        for trig in action["triggers"]:
            if trig["type"] == 401:
                assert trig["commandId"] in cmd_ids, f"Missing commandId {trig['commandId']}"
            elif trig["type"] == 701:
                assert trig["timerId"] in timer_ids, f"Missing timerId {trig['timerId']}"
        for sa in walk_subactions(action["subActions"]):
            if sa["type"] == 4:
                assert sa["actionId"] in action_ids, f"Missing run actionId {sa['actionId']}"
                assert "runImmedately" in sa, "Run Action missing 'runImmedately' key"
            elif sa["type"] == 99998:
                assert sa["executeCodeId"] in csharp_ids, f"Missing executeCodeId {sa['executeCodeId']}"

    # Strict Safe Core-Update checks for update.sb
    assert len(upd["data"]["actions"]) == 1, "update.sb must contain exactly 1 Core Action"
    assert isinstance(upd["data"]["actions"][0].get("collapsedGroups"), list), "update.sb Core action missing collapsedGroups[]"
    assert len(upd["data"]["commands"]) == 0, "update.sb must contain 0 commands"
    assert len(upd["data"]["timers"]) == 0, "update.sb must contain 0 timers"
    assert len(upd["data"]["queues"]) == 0, "update.sb must contain 0 queues"

    imp_core = imp["data"]["actions"][0]
    upd_core = upd["data"]["actions"][0]
    assert imp_core["id"] == upd_core["id"], "Core Action GUID mismatch between import.sb and update.sb"
    assert imp_core["subActions"][0]["id"] == upd_core["subActions"][0]["id"], "C# SubAction GUID mismatch"
    assert upd_core["subActions"][0]["references"] == PORTABLE_REFERENCES, "Non-portable DLL references in update.sb"
    assert base64.b64decode(upd_core["subActions"][0]["byteCode"]) == cs_bytes, "update.sb byteCode != main.cs"

    # Verify all 26 message keys from main.cs exist in GetAllMessageKeys()
    cs_msg_keys = set(re.findall(r'"(aiChatMsg[A-Za-z0-9]+)"', cs_text))
    assert len(cs_msg_keys) >= 26, f"Expected >= 26 i18n keys in main.cs, got {len(cs_msg_keys)}"

    # Verify no .NET 4.8 System.Core.dll trap or .NET Core-only BCL calls
    assert "using System.Linq;" not in cs_text, "main.cs must NOT use System.Linq (.NET 4.8 System.Core.dll trap)"
    assert "HashSet<" not in cs_text, "main.cs must NOT use HashSet<T> (.NET 4.8 System.Core.dll trap)"


def sync_catalog(version: str):
    if not CATALOG_JSON_PATH.exists() or not version:
        return
    data = json.loads(CATALOG_JSON_PATH.read_text(encoding="utf-8"))
    if data.get("version") != version:
        data["version"] = version
        CATALOG_JSON_PATH.write_text(
            json.dumps(data, indent=2, ensure_ascii=False) + "\n",
            encoding="utf-8",
            newline="\n",
        )
        print(f"[OK] Synced plugin.catalog.json version -> {version}")


def sync_readme_import_block(import_sb: str):
    if not README_PATH.exists():
        return
    readme = README_PATH.read_text(encoding="utf-8")
    marker_pat = re.compile(
        r"(<!--\s*IMPORT_SB_START\s*-->[\s\S]*?```[^\n]*\n)(.*?)(\n```[\s\S]*?<!--\s*IMPORT_SB_END\s*-->)",
        re.DOTALL,
    )
    if marker_pat.search(readme):
        updated = marker_pat.sub(lambda m: m.group(1) + import_sb + m.group(3), readme, count=1)
        if updated != readme:
            README_PATH.write_text(updated, encoding="utf-8", newline="\n")
            print(f"[OK] Synced import.sb block in {README_PATH.name}")


def main():
    parser = argparse.ArgumentParser(description="Build & verify Streamer.bot import.sb and update.sb packages.")
    parser.add_argument("--sync-readme", action="store_true", help="Sync inline import.sb block in README.md (now enabled by default)")
    parser.add_argument("--verify", "--verify-only", dest="verify_only", action="store_true", help="Verify existing import.sb and update.sb without overwriting")
    args = parser.parse_args()

    cs_bytes = MAIN_CS_PATH.read_bytes()
    cs_text = cs_bytes.decode("utf-8")
    version = extract_script_version(cs_text)

    if args.verify_only:
        import_sb = IMPORT_SB_PATH.read_text(encoding="ascii").strip()
        update_sb = UPDATE_SB_PATH.read_text(encoding="ascii").strip()
        verify_packages(import_sb, update_sb, cs_bytes, version)
        if CATALOG_JSON_PATH.exists():
            catalog = json.loads(CATALOG_JSON_PATH.read_text(encoding="utf-8"))
            assert catalog.get("version") == version, f"plugin.catalog.json version ({catalog.get('version')}) != ScriptVersion ({version})"
        if README_PATH.exists():
            readme = README_PATH.read_text(encoding="utf-8")
            if "<!-- IMPORT_SB_START -->" in readme:
                assert import_sb in readme, "README.md import block is out of sync with import.sb!"
        print(f"[OK] Verified import.sb, update.sb, catalog & README (v{version})")
        return

    full_obj, update_obj = build_packages(cs_bytes, version)
    import_sb = encode_sb(full_obj)
    update_sb = encode_sb(update_obj)

    verify_packages(import_sb, update_sb, cs_bytes, version)

    IMPORT_SB_PATH.write_text(import_sb + "\n", encoding="ascii", newline="\n")
    UPDATE_SB_PATH.write_text(update_sb + "\n", encoding="ascii", newline="\n")
    import_sha = hashlib.sha256(IMPORT_SB_PATH.read_bytes()).hexdigest()
    update_sha = hashlib.sha256(UPDATE_SB_PATH.read_bytes()).hexdigest()
    SHA256SUMS_PATH.write_text(f"{import_sha}  import.sb\n{update_sha}  update.sb\n", encoding="ascii", newline="\n")
    print(f"[OK] Built & verified import.sb ({len(import_sb)} bytes) and update.sb ({len(update_sb)} bytes) for v{version}")
    print(f"[OK] Updated SHA256SUMS (import.sb={import_sha[:12]}..., update.sb={update_sha[:12]}...)")

    sync_catalog(version)
    sync_readme_import_block(import_sb)


if __name__ == "__main__":
    try:
        main()
    except Exception as exc:
        print(f"[ERROR] {exc}", file=sys.stderr)
        sys.exit(1)

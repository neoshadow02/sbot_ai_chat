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
import json
import re
import sys
import uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parent
MAIN_CS_PATH = ROOT / "main.cs"
IMPORT_SB_PATH = ROOT / "import.sb"
UPDATE_SB_PATH = ROOT / "update.sb"
README_PATH = ROOT / "README.md"

# Deterministic UUIDv5 namespace for neoshadow02/sbot_ai_chat
NAMESPACE_SBOT_AICHAT = uuid.uuid5(uuid.NAMESPACE_URL, "https://github.com/neoshadow02/sbot_ai_chat")
DEFAULT_QUEUE_ID = "00000000-0000-0000-0000-000000000000"

PORTABLE_REFERENCES = [
    r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\mscorlib.dll",
    r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.dll",
    r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Core.dll",
    r".\Newtonsoft.Json.dll",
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


def make_command(key: str, command_text: str, group: str = "[AI] [Chat]", mode: int = 0) -> dict:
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


def make_action(key: str, name: str, sub_actions: list, triggers: list = None, group: str = "[AI] [Chat]", concurrent: bool = False) -> dict:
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
        "AI Chat - Core",
        sub_actions=[core_csharp_sub],
        triggers=[],
        group="[AI] [Chat]",
        concurrent=False,
    )

    # Action: Settings - Config
    config_action = make_action(
        "action:settings_config",
        "AI Chat - Settings - Config",
        sub_actions=[
            make_comment(
                "cfg:comment_security",
                "SECURITY: Leave aiChatApiKey EMPTY! Save your API key in <Streamer.bot>\\plugins\\sbot_ai_chat\\data\\api_key.txt or env var SBOT_AI_CHAT_API_KEY so it is never exported or leaked.",
                index=0,
                color="#FF8000",
            ),
            make_group(
                "cfg:grp_provider",
                "1. Provider & Model (gemini, openai, anthropic, openrouter, groq, ollama, custom)",
                index=1,
                color="#00FFFF",
                children=[
                    make_set_arg("cfg:provider", "aiChatProvider", "gemini", 0),
                    make_set_arg("cfg:model", "aiChatModel", "gemini-3.5-flash-lite", 1),
                    make_set_arg("cfg:fallbackModel", "aiChatFallbackModel", "gemma-4-26b-a4b-it", 2),
                    make_set_arg("cfg:apiUrl", "aiChatApiUrl", "", 3),
                    make_set_arg("cfg:apiKey", "aiChatApiKey", "", 4),
                    make_set_arg("cfg:allowLocalHttp", "aiChatAllowInsecureLocalHttp", "false", 5),
                ],
            ),
            make_group(
                "cfg:grp_persona",
                "2. Persona, Memory & Output",
                index=2,
                color="#00FFFF",
                children=[
                    make_set_arg(
                        "cfg:systemPrompt",
                        "aiChatSystemPrompt",
                        "Du bist ein hilfreicher, lockerer Twitch-Chat-Assistent. Antworte kurz und prägnant in maximal 1-2 Sätzen (unter 350 Zeichen), ohne Markdown-Formatierung, ohne Listen und ohne Twitch-Slash-Befehle. Antworte in der Sprache der Frage.",
                        0,
                    ),
                    make_set_arg("cfg:temperature", "aiChatTemperature", "0.7", 1),
                    make_set_arg("cfg:maxOutputTokens", "aiChatMaxOutputTokens", "250", 2),
                    make_set_arg("cfg:geminiThinkingBudget", "aiChatGeminiThinkingBudget", "-1", 3),
                    make_set_arg("cfg:memoryMode", "aiChatMemoryMode", "channel", 4),
                    make_set_arg("cfg:memoryTurns", "aiChatMemoryTurns", "4", 5),
                    make_set_arg("cfg:mentionUser", "aiChatMentionUser", "true", 6),
                    make_set_arg("cfg:stripMarkdown", "aiChatStripMarkdown", "true", 7),
                    make_set_arg("cfg:maxChatMessages", "aiChatMaxChatMessages", "1", 8),
                    make_set_arg("cfg:timeoutSeconds", "aiChatTimeoutSeconds", "20", 9),
                ],
            ),
            make_group(
                "cfg:grp_cost",
                "3. Cost Protection & Permissions",
                index=3,
                color="#FFA500",
                children=[
                    make_set_arg("cfg:enabled", "aiChatEnabled", "true", 0),
                    make_set_arg("cfg:allowedRoles", "aiChatAllowedRoles", "everyone", 1),
                    make_set_arg("cfg:globalCooldown", "aiChatGlobalCooldownSeconds", "10", 2),
                    make_set_arg("cfg:userCooldown", "aiChatUserCooldownSeconds", "30", 3),
                    make_set_arg("cfg:modBypass", "aiChatModBypassCooldown", "true", 4),
                    make_set_arg("cfg:maxDaily", "aiChatMaxDailyRequests", "100", 5),
                    make_set_arg("cfg:maxPromptLen", "aiChatMaxPromptLength", "300", 6),
                ],
            ),
            make_group(
                "cfg:grp_update",
                "4. Update System",
                index=4,
                color="#80FF00",
                children=[
                    make_set_arg("cfg:checkUpdates", "aiChatCheckForUpdates", "true", 0),
                    make_set_arg("cfg:updateNotify", "aiChatUpdateNotifyChat", "true", 1),
                ],
            ),
        ],
    )

    # Action: Settings - Language (Strict streamerbot-updater-i18n standard)
    lang_action = make_action(
        "action:settings_language",
        "AI Chat - Settings - Language",
        sub_actions=[
            make_comment(
                "lang:comment_header",
                "Available Built-in Languages: custom, de (German), en (English), es (Spanish), fr (French), pt-br (Portuguese), tr (Turkish), nl (Dutch), pl (Polish)",
                index=0,
                color="#80FF00",
            ),
            make_set_arg("lang:language", "aiChatLanguage", "de", index=1),
            make_group(
                "lang:grp_custom_root",
                "Custom Language: Only applies when %aiChatLanguage% is set to 'custom'",
                index=2,
                color="#00FFFF",
                children=[
                    make_group(
                        "lang:grp_general",
                        "1. General & Usage",
                        index=0,
                        color="#80D4FF",
                        children=[
                            make_set_arg("lang:msg_usage", "aiChatMsgUsage", "🤖 Nutzung: !ai <Deine Frage> (z. B. !ai Erkläre mir Schwarze Löcher in einem Satz)", 0),
                            make_set_arg("lang:msg_disabled", "aiChatMsgDisabled", "⏸️ Der AI-Chat ist aktuell deaktiviert.", 1),
                            make_set_arg("lang:msg_role_denied", "aiChatMsgRoleDenied", "🔒 %user%, !ai ist aktuell nur für %role% freigeschaltet.", 2),
                            make_set_arg("lang:msg_too_long", "aiChatMsgPromptTooLong", "✂️ %user%, deine Frage ist zu lang (max. %max% Zeichen).", 3),
                            make_set_arg("lang:msg_busy", "aiChatMsgBusy", "⏳ %user%, ich beantworte gerade noch eine andere Frage. Versuch es gleich nochmal!", 4),
                        ],
                    ),
                    make_group(
                        "lang:grp_limits",
                        "2. Cooldown & Cost Limits",
                        index=1,
                        color="#80D4FF",
                        children=[
                            make_set_arg("lang:msg_global_cd", "aiChatMsgGlobalCooldown", "⏱️ %user%, der AI-Chat hat noch %seconds%s Cooldown.", 0),
                            make_set_arg("lang:msg_user_cd", "aiChatMsgUserCooldown", "⏱️ %user%, bitte warte noch %seconds%s bis zu deiner nächsten Frage.", 1),
                            make_set_arg("lang:msg_daily_limit", "aiChatMsgDailyLimitReached", "🛑 Das tägliche AI-Anfragelimit (%limit%) wurde erreicht (Kostenschutz). Morgen geht es weiter!", 2),
                        ],
                    ),
                    make_group(
                        "lang:grp_errors",
                        "3. API & Errors",
                        index=2,
                        color="#80D4FF",
                        children=[
                            make_set_arg("lang:msg_missing_key", "aiChatMsgMissingApiKey", "⚠️ AI-Chat ist noch nicht konfiguriert (API-Key fehlt). Details im Streamer.bot-Log.", 0),
                            make_set_arg("lang:msg_api_err", "aiChatMsgApiError", "⚠️ %user%, die AI konnte gerade nicht antworten. Details im Streamer.bot-Log.", 1),
                            make_set_arg("lang:msg_rate_limited", "aiChatMsgRateLimited", "🚦 %user%, der AI-Anbieter meldet gerade ein Rate-Limit oder aufgebrauchtes Kontingent. Bitte später erneut versuchen.", 2),
                            make_set_arg("lang:msg_empty", "aiChatMsgEmptyResponse", "🤔 %user%, die AI hat keine verwertbare Antwort geliefert.", 3),
                        ],
                    ),
                    make_group(
                        "lang:grp_admin",
                        "4. Admin & Control",
                        index=3,
                        color="#80D4FF",
                        children=[
                            make_set_arg("lang:msg_enabled_set", "aiChatMsgEnabledSet", "✅ AI-Chat (!ai) wurde aktiviert.", 0),
                            make_set_arg("lang:msg_disabled_set", "aiChatMsgDisabledSet", "⏸️ AI-Chat (!ai) wurde deaktiviert.", 1),
                            make_set_arg("lang:msg_memory_cleared", "aiChatMsgMemoryCleared", "🧹 Der AI-Gesprächsverlauf wurde zurückgesetzt.", 2),
                            make_set_arg("lang:msg_limit_reset", "aiChatMsgDailyLimitReset", "🔄 Der tägliche AI-Anfragezähler wurde zurückgesetzt.", 3),
                            make_set_arg("lang:msg_stats", "aiChatMsgStats", "🤖 AI-Chat v%version% | Status: %status% | %provider% (%model%) | Heute: %dailyRequests%/%dailyLimit% Anfragen (%dailyTokens% Tokens) | Gesamt: %totalRequests%", 4),
                            make_set_arg("lang:msg_perm_denied", "aiChatMsgPermissionDenied", "❌ %user%, du hast keine Berechtigung für diesen Befehl! (Nur Moderatoren/Broadcaster)", 5),
                        ],
                    ),
                    make_group(
                        "lang:grp_update",
                        "5. Update System",
                        index=4,
                        color="#80D4FF",
                        children=[
                            make_set_arg("lang:msg_upd_avail", "aiChatMsgUpdateAvailable", "🔔 AI-Chat-Update verfügbar! Aktuell: v%currentVersion% → Neu: v%latestVersion% | %url%", 0),
                            make_set_arg("lang:msg_upd_ok", "aiChatMsgUpdateUpToDate", "✅ AI-Chat ist auf dem neuesten Stand (v%currentVersion%).", 1),
                            make_set_arg("lang:msg_upd_fail", "aiChatMsgUpdateCheckFailed", "⚠️ Update-Prüfung fehlgeschlagen (aktuell: v%currentVersion%). Details im Streamer.bot-Log.", 2),
                            make_set_arg("lang:msg_upd_denied", "aiChatMsgUpdateDenied", "❌ %user%, nur der Broadcaster darf den Update-Check ausführen!", 3),
                            make_set_arg("lang:msg_dl_ok", "aiChatMsgUpdateDownloadSuccess", "📦 Update v%latestVersion% gespeichert (%filePath%) & in die Zwischenablage kopiert! In Streamer.bot: Import → Strg+V → Import.", 4),
                            make_set_arg("lang:msg_dl_file", "aiChatMsgUpdateDownloadFileOnly", "📦 Update v%latestVersion% gespeichert unter: %filePath% (Inhalt kopieren → Streamer.bot → Import).", 5),
                            make_set_arg("lang:msg_dl_fail", "aiChatMsgUpdateDownloadFailed", "❌ Download von Update v%latestVersion% fehlgeschlagen. Details im Streamer.bot-Log.", 6),
                            make_set_arg("lang:msg_dl_denied", "aiChatMsgUpdateDownloadDenied", "❌ %user%, nur der Broadcaster darf das Update herunterladen!", 7),
                        ],
                    ),
                ],
            ),
        ],
    )

    # Commands
    cmd_ai = make_command("cmd:ai", "!ai", group="[AI] [Chat]", mode=0)
    cmd_update = make_command("cmd:aiUpdate", "!aiUpdate", group="[AI] [Chat]", mode=0)
    cmd_getupdate = make_command("cmd:aiGetUpdate", "!aiGetUpdate", group="[AI] [Chat]", mode=0)

    def make_load_settings_group(prefix: str) -> dict:
        return make_group(
            f"{prefix}:grp_load_settings",
            "Load Settings",
            index=0,
            color="#80FF00",
            children=[
                make_run_action(f"{prefix}:run_config", config_action["id"], 0),
                make_run_action(f"{prefix}:run_lang", lang_action["id"], 1),
            ],
        )

    # Action: Main !ai Command (concurrent=True so spam hits _requestInFlight immediately without queueing up)
    ai_cmd_action = make_action(
        "action:cmd_ai",
        "AI Chat - Command (!ai)",
        triggers=[make_command_trigger("trig:cmd_ai", cmd_ai["id"])],
        sub_actions=[
            make_load_settings_group("cmd_ai"),
            make_execute_csharp_method("cmd_ai:exec", core_csharp_id, "Execute", index=1),
        ],
        concurrent=True,
    )

    # Action: Manual Update Check (!aiUpdate)
    upd_cmd_action = make_action(
        "action:cmd_update",
        "AI Chat - Update Check (!aiUpdate)",
        triggers=[make_command_trigger("trig:cmd_update", cmd_update["id"])],
        sub_actions=[
            make_load_settings_group("cmd_update"),
            make_execute_csharp_method("cmd_update:exec", core_csharp_id, "CheckUpdateManual", index=1),
        ],
    )

    # Action: 1-Click Update Download (!aiGetUpdate)
    dl_cmd_action = make_action(
        "action:cmd_getupdate",
        "AI Chat - Download Update (!aiGetUpdate)",
        triggers=[make_command_trigger("trig:cmd_getupdate", cmd_getupdate["id"])],
        sub_actions=[
            make_load_settings_group("cmd_getupdate"),
            make_execute_csharp_method("cmd_getupdate:exec", core_csharp_id, "DownloadUpdate", index=1),
        ],
    )

    # Action: Optional Startup Update Check
    startup_action = make_action(
        "action:startup_update",
        "AI Chat - Startup Update Check",
        triggers=[make_test_trigger("trig:startup_test")],
        sub_actions=[
            make_load_settings_group("startup_upd"),
            make_execute_csharp_method("startup_upd:exec", core_csharp_id, "CheckForUpdate", index=1),
        ],
    )

    full_import_obj = {
        "meta": {
            "name": "AI Chat (!ai)",
            "author": "NEoShadow02",
            "version": version,
            "description": "Multi-Provider AI Chatbot (!ai) for Streamer.bot (Google Gemini, OpenAI, Anthropic, OpenRouter, Groq, Ollama & Custom) with Cost Protection, 8 Languages (+ Custom) and 1-Click Updates.",
            "autoRunAction": None,
            "minimumVersion": None,
        },
        "data": {
            "actions": [
                core_action,
                config_action,
                lang_action,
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
            "description": "Safe Core-Update for AI Chat (!ai): updates only the C# Core Engine while preserving all user settings, custom texts, and triggers.",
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


def verify_packages(import_sb: str, update_sb: str, cs_bytes: bytes, expected_version: str):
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
        assert action["queue"] in queue_ids, f"Action {action['name']} references missing queue"
        for sa in walk_subactions(action["subActions"]):
            if sa["type"] == 99999:
                csharp_ids.add(sa["id"])
                decoded_cs = base64.b64decode(sa["byteCode"])
                assert decoded_cs == cs_bytes, "import.sb byteCode != main.cs"
                assert sa["references"] == PORTABLE_REFERENCES, "Non-portable DLL references in import.sb"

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
    assert len(upd["data"]["commands"]) == 0, "update.sb must contain 0 commands"
    assert len(upd["data"]["timers"]) == 0, "update.sb must contain 0 timers"
    assert len(upd["data"]["queues"]) == 0, "update.sb must contain 0 queues"

    imp_core = imp["data"]["actions"][0]
    upd_core = upd["data"]["actions"][0]
    assert imp_core["id"] == upd_core["id"], "Core Action GUID mismatch between import.sb and update.sb"
    assert imp_core["subActions"][0]["id"] == upd_core["subActions"][0]["id"], "C# SubAction GUID mismatch"
    assert base64.b64decode(upd_core["subActions"][0]["byteCode"]) == cs_bytes, "update.sb byteCode != main.cs"

    # Verify all 26 message keys from main.cs exist in Settings - Language
    lang_action = [a for a in imp["data"]["actions"] if a["name"] == "AI Chat - Settings - Language"][0]
    lang_vars = {sa["variableName"] for sa in walk_subactions(lang_action["subActions"]) if sa["type"] == 123}
    cs_text = cs_bytes.decode("utf-8")
    cs_msg_keys = set(re.findall(r'"(aiChatMsg[A-Za-z0-9]+)"', cs_text))
    missing_keys = cs_msg_keys - lang_vars
    assert not missing_keys, f"Missing i18n keys in Settings - Language: {sorted(missing_keys)}"

    # Verify no .NET 4.8 System.Core.dll trap (System.Linq / HashSet)
    assert "using System.Linq;" not in cs_text, "main.cs must NOT use System.Linq (.NET 4.8 System.Core.dll trap)"
    assert "HashSet<" not in cs_text, "main.cs must NOT use HashSet<T> (.NET 4.8 System.Core.dll trap)"


def sync_readme_import_block(import_sb: str):
    if not README_PATH.exists():
        return
    readme = README_PATH.read_text(encoding="utf-8")
    marker_start = "<!-- IMPORT_SB_START -->"
    marker_end = "<!-- IMPORT_SB_END -->"
    if marker_start in readme and marker_end in readme:
        pattern = re.compile(re.escape(marker_start) + r".*?" + re.escape(marker_end), re.DOTALL)
        replacement = f"{marker_start}\n```text\n{import_sb}\n```\n{marker_end}"
        updated = pattern.sub(replacement, readme, count=1)
        README_PATH.write_text(updated, encoding="utf-8")
        print(f"[OK] Synced import.sb block in {README_PATH.name}")


def main():
    parser = argparse.ArgumentParser(description="Build & verify Streamer.bot import.sb and update.sb packages.")
    parser.add_argument("--sync-readme", action="store_true", help="Sync inline import.sb block in README.md")
    parser.add_argument("--verify-only", action="store_true", help="Verify existing import.sb and update.sb without overwriting")
    args = parser.parse_args()

    cs_bytes = MAIN_CS_PATH.read_bytes()
    cs_text = cs_bytes.decode("utf-8")
    version = extract_script_version(cs_text)

    if args.verify_only:
        import_sb = IMPORT_SB_PATH.read_text(encoding="ascii").strip()
        update_sb = UPDATE_SB_PATH.read_text(encoding="ascii").strip()
        verify_packages(import_sb, update_sb, cs_bytes, version)
        if README_PATH.exists():
            readme = README_PATH.read_text(encoding="utf-8")
            if "<!-- IMPORT_SB_START -->" in readme:
                assert import_sb in readme, "README.md import block is out of sync with import.sb!"
        print(f"[OK] Verified import.sb & update.sb (v{version})")
        return

    full_obj, update_obj = build_packages(cs_bytes, version)
    import_sb = encode_sb(full_obj)
    update_sb = encode_sb(update_obj)

    verify_packages(import_sb, update_sb, cs_bytes, version)

    IMPORT_SB_PATH.write_text(import_sb + "\n", encoding="ascii")
    UPDATE_SB_PATH.write_text(update_sb + "\n", encoding="ascii")
    print(f"[OK] Built & verified import.sb ({len(import_sb)} bytes) and update.sb ({len(update_sb)} bytes) for v{version}")

    if args.sync_readme:
        sync_readme_import_block(import_sb)


if __name__ == "__main__":
    try:
        main()
    except Exception as exc:
        print(f"[ERROR] {exc}", file=sys.stderr)
        sys.exit(1)

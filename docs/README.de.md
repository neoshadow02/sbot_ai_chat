🌐 **Sprachen:** **🇩🇪 Deutsch** · [🇬🇧 English](README.en.md) · [🇪🇸 Español](README.es.md) · [🇫🇷 Français](README.fr.md) · [🇧🇷 Português](README.pt-br.md) · [🇹🇷 Türkçe](README.tr.md) · [🇳🇱 Nederlands](README.nl.md) · [🇵🇱 Polski](README.pl.md)

# 🤖 Streamer.bot AI Chat (`sbot_ai_chat`)

![Streamer.bot](https://img.shields.io/badge/Streamer.bot-v1.0.7%2B-blueviolet)
![C#](https://img.shields.io/badge/C%23-7.3%20%2F%20.NET%204.8-blue)
![Sprachen](https://img.shields.io/badge/Sprachen-8%20%2B%20custom-brightgreen)
![Version](https://img.shields.io/badge/Version-v1.2.0-0284c7)
![License](https://img.shields.io/badge/License-Apache--2.0-lightgrey)

> 🧩 **Tipp:** Dieses Plugin lässt sich auch per 1-Klick über das **[Streamer.bot Plugin Center](https://github.com/neoshadow02/sbot_plugin_center)** installieren und aktuell halten.

Eine sichere, kostenbewusste **Multi-Provider-AI-Chatbot-Erweiterung** für **Streamer.bot (v1.0.7+)** mit dem Chat-Befehl **`!ai`**, nativer **mehrsprachiger 6-Tab-WPF-Dark-Mode-Settings-GUI** (automatische Windows-Spracherkennung beim ersten Start), Live-Changelog und Dual-Channel GitHub-Updater (`stable` / `dev`).

Standardmäßig vorkonfiguriert für **Google Gemini (Google AI Studio – inkl. Free Tier)** und flexibel umschaltbar auf **OpenAI (ChatGPT)**, **Anthropic (Claude)**, **OpenRouter**, **Groq**, lokales **Ollama / LM Studio** (100 % kostenlos) oder jeden anderen **OpenAI-kompatiblen Anbieter**.

---

## ✨ Highlights

- **🖥️ Mehrsprachige Dark-Mode WPF Settings-GUI (6 Tabs):** Startet automatisch in deiner Windows-Betriebssystemsprache (`de`, `en`, `es`, `fr`, `pt-br`, `tr`, `nl`, `pl`; Fallback `en`). Ein Sprachwechsel in Tab 3 aktualisiert die Oberfläche live und speichert die Auswahl in `plugins\sbot_ai_chat\data\settings.json`. Im `custom`-Modus bleibt die GUI auf Englisch, während Chat-Nachrichten deine eigenen Texte verwenden.
  1. **1. Provider & API** *(Allgemein + Live-Global-Variablen-Editor für `AICHAT_*`)*
  2. **2. Schutz & Chat** *(Kostenschutz, Rollen, Tageslimit, Cooldowns, Prompt-Limit, Memory & Chat-Ausgabe)*
  3. **3. Sprache & Texte** *(8 Sprachen + `custom`, Vorlagen-Übernahme, Platzhalter-Chips & Live-Vorschau für alle 26 Chat-Texte)*
  4. **4. Update & Kanal** *(`Stable` / `Dev`, 3-Farben-Statusbanner, 1-Klick-Download & Rollback auf Stable)*
  5. **5. System & Status** *(1s-Live-Status, AI-Verlauf löschen, Tageslimit zurücksetzen, `settings.json` neu laden, Debug-Logging & Legacy-Migration)*
  6. **6. Changelog** *(asynchroner GitHub-Verlauf für Dev-Commits & Releases)*
- **🧠 Multi-Provider-fähig:** Native **Google Gemini API**, **OpenAI**, **Anthropic Claude**, **OpenRouter**, **Groq**, **Ollama** (lokal) & **Custom**.
- **🛡️ Eingebauter Kostenschutz:** Tageslimit, Global-/User-Cooldowns, maximale Prompt-Länge, Output-Token-Limit, Gemini Thinking-Budget-Schutz, Rollen-Beschränkung, Live-Statistiken (`!ai stats`) und Not-Aus (`!ai off`).
- **🔐 Sicherer API-Key-Schutz:** Maskiert in `plugins\sbot_ai_chat\data\api_key.txt` oder Umgebungsvariable `SBOT_AI_CHAT_API_KEY` — **niemals** in `settings.json` oder `.sb`-Exporten und automatisch aus Logs geschwärzt.
- **🔊 TTS & Overlay ready:** Stellt `%aiResponse%`, `%aiPrompt%`, `%aiProvider%`, `%aiModel%`, `%aiInputTokens%` und `%aiOutputTokens%` als Streamer.bot-Argumente bereit.

---

## 🚀 Schnellstart & Installation

1. Öffne **Streamer.bot** (v1.0.7+) → **Import** → füge den Inhalt von [`import.sb`](../import.sb) ein und klicke auf **Import** *(der vollständige Inline-Import-Block steht in der [Haupt-README](../README.md))*.
2. Öffne **`[AI Chat] - Settings GUI - Open GUI`** *(Rechtsklick → **Test Trigger**)* → Tab **1. Provider & API**, trage deinen API-Key ein (`💾 Key`) und klicke auf **💾 Speichern**.
3. Teste im Chat: `!ai Erkläre in einem Satz, warum der Himmel blau ist.`

---

## 🎮 Befehle

| Befehl | Berechtigung | Beschreibung |
| :--- | :--- | :--- |
| **`!ai <Frage>`** | Konfigurierbar | Sendet die Frage an die AI und postet die Antwort im Chat. |
| **`!ai`** / **`!ai help`** | Alle | Zeigt die kurze Nutzungshilfe an. |
| **`!ai on`** / **`!ai off`** | Mod / Broadcaster | Aktiviert oder deaktiviert den AI-Chat sofort (Not-Aus). |
| **`!ai reset`** / **`clear`** | Mod / Broadcaster | Löscht den Gesprächsverlauf (Memory). |
| **`!ai stats`** / **`status`** | Mod / Broadcaster | Zeigt Version, Status, Provider, Modell, Tagesanfragen & Tokens. |
| **`!ai resetlimit`** | **Nur Broadcaster** | Setzt Tagesanfragen und Tokenzähler auf 0 zurück. |
| **`!aiUpdate [stable\|dev]`** | **Nur Broadcaster** | Prüft GitHub auf neue Updates im gewählten Kanal. |
| **`!aiGetUpdate [force] [full] [stable\|dev]`** | **Nur Broadcaster** | Lädt [`update.sb`](../update.sb) (oder mit `full` [`import.sb`](../import.sb)) inkl. SHA256-Prüfung herunter. |

---

## 🔄 Updates & Lizenz

- Für reguläre Updates [`update.sb`](../update.sb) verwenden (aktualisiert nur die Core-Engine; alle Einstellungen & Keys bleiben erhalten).
- Lizenz: **Apache-2.0** — siehe [LICENSE](../LICENSE).

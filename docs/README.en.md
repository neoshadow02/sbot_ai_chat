🌐 **Languages:** [🇩🇪 Deutsch](README.de.md) · **🇬🇧 English** · [🇪🇸 Español](README.es.md) · [🇫🇷 Français](README.fr.md) · [🇧🇷 Português](README.pt-br.md) · [🇹🇷 Türkçe](README.tr.md) · [🇳🇱 Nederlands](README.nl.md) · [🇵🇱 Polski](README.pl.md)

# 🤖 Streamer.bot AI Chat (`sbot_ai_chat`)

![Streamer.bot](https://img.shields.io/badge/Streamer.bot-v1.0.7%2B-blueviolet)
![C#](https://img.shields.io/badge/C%23-7.3%20%2F%20.NET%204.8-blue)
![Languages](https://img.shields.io/badge/Languages-8%20%2B%20custom-brightgreen)
![Version](https://img.shields.io/badge/Version-v1.2.0-0284c7)
![License](https://img.shields.io/badge/License-Apache--2.0-lightgrey)

> 🧩 **Tip:** You can also install and update this plugin with 1 click via the **[Streamer.bot Plugin Center](https://github.com/neoshadow02/sbot_plugin_center)**.

A safe, cost-conscious **multi-provider AI chatbot extension** for **Streamer.bot (v1.0.7+)** with the **`!ai`** chat command, native **multilingual 6-tab WPF Dark-Mode Settings GUI** (auto-detecting your Windows OS language on first launch), live changelog, and dual-channel GitHub updater (`stable` / `dev`).

---

## ✨ Highlights

- **🖥️ Native Multilingual Dark-Mode WPF Settings GUI (6 Tabs):** Automatically opens in your Windows OS language (`de`, `en`, `es`, `fr`, `pt-br`, `tr`, `nl`, `pl`; fallback `en`). Changing the language in Tab 3 updates the GUI live and persists to `plugins\sbot_ai_chat\data\settings.json`. In `custom` mode, the GUI uses English while chat messages use your custom texts.
- **🧠 Multi-Provider Ready:** Native **Google Gemini**, **OpenAI**, **Anthropic Claude**, **OpenRouter**, **Groq**, local **Ollama / LM Studio**, and **Custom** OpenAI-compatible endpoints.
- **🛡️ Built-in Cost Guardrails:** Daily request cap, global & per-user cooldowns, max prompt length, max output tokens, role permissions, live stats (`!ai stats`), and kill switch (`!ai off`).
- **🔐 Secure API Key Handling:** Stored in `plugins\sbot_ai_chat\data\api_key.txt` or `SBOT_AI_CHAT_API_KEY` — never in `settings.json` or `.sb` exports.
- **🔊 TTS & Overlay Ready:** Exposes `%aiResponse%`, `%aiPrompt%`, `%aiProvider%`, `%aiModel%`, `%aiInputTokens%`, and `%aiOutputTokens%`.

---

## 🚀 Quick Start

1. Open **Streamer.bot** (v1.0.7+) → **Import** → paste the contents of [`import.sb`](../import.sb) *(or copy the inline block from the [main README](../README.md))*.
2. Run **`[AI Chat] - Settings GUI - Open GUI`** *(Right-click → **Test Trigger**)* → Tab **1. Provider & API**, enter your API key (`💾 Key`), and click **`💾 Save`**.
3. Test in chat: `!ai Explain in one sentence why the sky is blue.`

---

## 🎮 Chat Commands

| Command | Permission | Description |
| :--- | :--- | :--- |
| **`!ai <question>`** | Configurable | Sends your question to the AI and posts the answer in chat. |
| **`!ai`** / **`!ai help`** | Everyone | Shows usage help. |
| **`!ai on`** / **`!ai off`** | Mod / Broadcaster | Enables or disables AI chat immediately. |
| **`!ai reset`** / **`clear`** | Mod / Broadcaster | Clears conversation memory. |
| **`!ai stats`** / **`status`** | Mod / Broadcaster | Shows version, status, provider, model, daily requests & tokens. |
| **`!ai resetlimit`** | **Broadcaster only** | Resets daily request and token counters. |
| **`!aiUpdate [stable\|dev]`** | **Broadcaster only** | Checks GitHub for updates. |
| **`!aiGetUpdate [force] [full] [stable\|dev]`** | **Broadcaster only** | Downloads [`update.sb`](../update.sb) (or [`import.sb`](../import.sb) with `full`) with SHA256 verification. |

---

## 🔄 Updates & License

- Use [`update.sb`](../update.sb) for regular updates so your `settings.json`, `api_key.txt`, and triggers stay intact.
- License: **Apache-2.0** — see [LICENSE](../LICENSE).

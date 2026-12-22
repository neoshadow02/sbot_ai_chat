🌐 **Talen:** [🇩🇪 Deutsch](README.de.md) · [🇬🇧 English](README.en.md) · [🇪🇸 Español](README.es.md) · [🇫🇷 Français](README.fr.md) · [🇧🇷 Português](README.pt-br.md) · [🇹🇷 Türkçe](README.tr.md) · **🇳🇱 Nederlands** · [🇵🇱 Polski](README.pl.md)

# 🤖 Streamer.bot AI Chat (`sbot_ai_chat`)

![Streamer.bot](https://img.shields.io/badge/Streamer.bot-v1.0.7%2B-blueviolet)
![C#](https://img.shields.io/badge/C%23-7.3%20%2F%20.NET%204.8-blue)
![Talen](https://img.shields.io/badge/Talen-8%20%2B%20custom-brightgreen)
![Version](https://img.shields.io/badge/Version-v1.2.0-0284c7)
![License](https://img.shields.io/badge/License-Apache--2.0-lightgrey)

> 🧩 **Tip:** Je kunt deze plugin ook met 1 klik installeren en bijwerken via het **[Streamer.bot Plugin Center](https://github.com/neoshadow02/sbot_plugin_center)**.

Een veilige, kostenbewuste **multi-provider AI-chatbot-extensie** voor **Streamer.bot (v1.0.7+)** met het commando **`!ai`**, een native **meertalige Dark-Mode WPF Settings-GUI met 6 tabbladen** (automatische Windows-taaldetectie bij de eerste start), live changelog en dual-channel GitHub-updater (`stable` / `dev`).

---

## ✨ Hoogtepunten

- **🖥️ Meertalige Dark-Mode WPF Settings-GUI (6 tabbladen):** Opent automatisch in je Windows-taal (`de`, `en`, `es`, `fr`, `pt-br`, `tr`, `nl`, `pl`; terugval op `en`). Een taalwijziging in tabblad 3 wordt direct zichtbaar en opgeslagen in `plugins\sbot_ai_chat\data\settings.json`. In de modus `custom` blijft de GUI in het Engels, terwijl chatberichten je eigen teksten gebruiken.
- **🧠 Multi-Provider:** Native **Google Gemini**, **OpenAI**, **Anthropic Claude**, **OpenRouter**, **Groq**, lokale **Ollama / LM Studio** (100% gratis) en elke OpenAI-compatibele API.
- **🛡️ Kostenbescherming:** Daglimiet, globale en gebruikerscooldowns, maximale promptlengte, output-tokenlimiet, rolrechten, statistieken (`!ai stats`) en noodstop (`!ai off`).
- **🔐 Veilige API-sleutel:** Opgeslagen in `plugins\sbot_ai_chat\data\api_key.txt` of `SBOT_AI_CHAT_API_KEY` — nooit in `settings.json` of `.sb`-exports.
- **🔊 TTS & Overlay ready:** Biedt `%aiResponse%`, `%aiPrompt%`, `%aiProvider%`, `%aiModel%`, `%aiInputTokens%` en `%aiOutputTokens%`.

---

## 🚀 Snelstart

1. Open **Streamer.bot** (v1.0.7+) → **Import** → plak de inhoud van [`import.sb`](../import.sb) *(of kopieer het blok uit de [hoofd-README](../README.md))*.
2. Start **`[AI Chat] - Settings GUI - Open GUI`** *(rechtermuisknop → **Test Trigger**)* → tabblad **1. Provider & API**, sla je API-sleutel op (`💾 Sleutel`) en klik op **`💾 Opslaan`**.
3. Test in de chat: `!ai Leg in één zin uit waarom de lucht blauw is.`

---

## 🎮 Commando's

| Commando | Rechten | Beschrijving |
| :--- | :--- | :--- |
| **`!ai <vraag>`** | Configureerbaar | Stuurt je vraag naar de AI en plaatst het antwoord in de chat. |
| **`!ai`** / **`!ai help`** | Iedereen | Toont korte gebruikshulp. |
| **`!ai on`** / **`!ai off`** | Mod / Broadcaster | Schakelt de AI-chat direct in of uit. |
| **`!ai reset`** / **`clear`** | Mod / Broadcaster | Wist het gespreksgeheugen. |
| **`!ai stats`** / **`status`** | Mod / Broadcaster | Toont versie, status, provider, model, dagelijkse aanvragen en tokens. |
| **`!ai resetlimit`** | **Alleen Broadcaster** | Zet dagelijkse tellers terug op 0. |
| **`!aiUpdate [stable\|dev]`** | **Alleen Broadcaster** | Controleert GitHub op updates. |
| **`!aiGetUpdate [force] [full] [stable\|dev]`** | **Alleen Broadcaster** | Downloadt [`update.sb`](../update.sb) (of [`import.sb`](../import.sb) met `full`) met SHA256-controle. |

---

## 🔄 Updates & Licentie

- Gebruik [`update.sb`](../update.sb) voor reguliere updates zodat instellingen en triggers behouden blijven.
- Licentie: **Apache-2.0** — zie [LICENSE](../LICENSE).

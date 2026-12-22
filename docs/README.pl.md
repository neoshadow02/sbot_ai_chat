🌐 **Języki:** [🇩🇪 Deutsch](README.de.md) · [🇬🇧 English](README.en.md) · [🇪🇸 Español](README.es.md) · [🇫🇷 Français](README.fr.md) · [🇧🇷 Português](README.pt-br.md) · [🇹🇷 Türkçe](README.tr.md) · [🇳🇱 Nederlands](README.nl.md) · **🇵🇱 Polski**

# 🤖 Streamer.bot AI Chat (`sbot_ai_chat`)

![Streamer.bot](https://img.shields.io/badge/Streamer.bot-v1.0.7%2B-blueviolet)
![C#](https://img.shields.io/badge/C%23-7.3%20%2F%20.NET%204.8-blue)
![Języki](https://img.shields.io/badge/J%C4%99zyki-8%20%2B%20custom-brightgreen)
![Version](https://img.shields.io/badge/Version-v1.2.0-0284c7)
![License](https://img.shields.io/badge/License-Apache--2.0-lightgrey)

> 🧩 **Wskazówka:** Tę wtyczkę możesz też zainstalować i aktualizować jednym kliknięciem przez **[Streamer.bot Plugin Center](https://github.com/neoshadow02/sbot_plugin_center)**.

Bezpieczne, oszczędne **rozszerzenie chatbota AI dla wielu dostawców** w **Streamer.bot (v1.0.7+)** z komendą **`!ai`**, natywnym **wielojęzycznym interfejsem WPF Dark-Mode z 6 zakładkami** (automatycznie wykrywa język Windows przy pierwszym uruchomieniu), dziennikiem zmian na żywo i dwukanałowym aktualizatorem GitHub (`stable` / `dev`).

---

## ✨ Najważniejsze funkcje

- **🖥️ Wielojęzyczne GUI WPF Dark-Mode (6 zakładek):** Otwiera się automatycznie w języku systemu Windows (`de`, `en`, `es`, `fr`, `pt-br`, `tr`, `nl`, `pl`; domyślnie `en`). Zmiana języka w zakładce 3 działa natychmiast i zapisuje się w `plugins\sbot_ai_chat\data\settings.json`. W trybie `custom` GUI używa angielskiego, a czat Twoich własnych tekstów.
- **🧠 Wielu dostawców:** Natywne **Google Gemini**, **OpenAI**, **Anthropic Claude**, **OpenRouter**, **Groq**, lokalne **Ollama / LM Studio** (100% za darmo) oraz dowolne API zgodne z OpenAI.
- **🛡️ Ochrona kosztów:** Dzienny limit zapytań, globalny i indywidualny cooldown, maksymalna długość promptu, limit tokenów wyjściowych, role, statystyki (`!ai stats`) i wyłącznik awaryjny (`!ai off`).
- **🔐 Bezpieczny klucz API:** Przechowywany w `plugins\sbot_ai_chat\data\api_key.txt` lub `SBOT_AI_CHAT_API_KEY` — nigdy w `settings.json` ani w eksportach `.sb`.
- **🔊 Gotowe na TTS i Overlays:** Udostępnia `%aiResponse%`, `%aiPrompt%`, `%aiProvider%`, `%aiModel%`, `%aiInputTokens%` oraz `%aiOutputTokens%`.

---

## 🚀 Szybki start

1. Otwórz **Streamer.bot** (v1.0.7+) → **Import** → wklej zawartość [`import.sb`](../import.sb) *(lub skopiuj blok z [głównego README](../README.md))*.
2. Uruchom **`[AI Chat] - Settings GUI - Open GUI`** *(prawy przycisk → **Test Trigger**)* → zakładka **1. Dostawca i API**, zapisz klucz API (`💾 Klucz`) i kliknij **`💾 Zapisz`**.
3. Przetestuj na czacie: `!ai Wyjaśnij w jednym zdaniu, dlaczego niebo jest niebieskie.`

---

## 🎮 Komendy

| Komenda | Uprawnienia | Opis |
| :--- | :--- | :--- |
| **`!ai <pytanie>`** | Konfigurowalne | Wysyła pytanie do AI i publikuje odpowiedź na czacie. |
| **`!ai`** / **`!ai help`** | Wszyscy | Pokazuje krótką pomoc. |
| **`!ai on`** / **`!ai off`** | Mod / Broadcaster | Natychmiast włącza lub wyłącza bota. |
| **`!ai reset`** / **`clear`** | Mod / Broadcaster | Czyści pamięć rozmowy. |
| **`!ai stats`** / **`status`** | Mod / Broadcaster | Pokazuje wersję, status, dostawcę, model, dzienne zapytania i tokeny. |
| **`!ai resetlimit`** | **Tylko Broadcaster** | Zeruje dzienny licznik zapytań i tokenów. |
| **`!aiUpdate [stable\|dev]`** | **Tylko Broadcaster** | Sprawdza aktualizacje na GitHubie. |
| **`!aiGetUpdate [force] [full] [stable\|dev]`** | **Tylko Broadcaster** | Pobiera [`update.sb`](../update.sb) (lub [`import.sb`](../import.sb) z `full`) z weryfikacją SHA256. |

---

## 🔄 Aktualizacje i Licencja

- Do zwykłych aktualizacji używaj [`update.sb`](../update.sb), aby zachować ustawienia i wyzwalacze.
- Licencja: **Apache-2.0** — zobacz [LICENSE](../LICENSE).

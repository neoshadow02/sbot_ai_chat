🌐 **Idiomas:** [🇩🇪 Deutsch](README.de.md) · [🇬🇧 English](README.en.md) · **🇪🇸 Español** · [🇫🇷 Français](README.fr.md) · [🇧🇷 Português](README.pt-br.md) · [🇹🇷 Türkçe](README.tr.md) · [🇳🇱 Nederlands](README.nl.md) · [🇵🇱 Polski](README.pl.md)

# 🤖 Streamer.bot AI Chat (`sbot_ai_chat`)

![Streamer.bot](https://img.shields.io/badge/Streamer.bot-v1.0.7%2B-blueviolet)
![C#](https://img.shields.io/badge/C%23-7.3%20%2F%20.NET%204.8-blue)
![Idiomas](https://img.shields.io/badge/Idiomas-8%20%2B%20custom-brightgreen)
![Version](https://img.shields.io/badge/Version-v1.2.0-0284c7)
![License](https://img.shields.io/badge/License-Apache--2.0-lightgrey)

> 🧩 **Consejo:** También puedes instalar y actualizar este plugin con 1 clic desde **[Streamer.bot Plugin Center](https://github.com/neoshadow02/sbot_plugin_center)**.

Una extensión segura y económica de **chatbot de IA multiprovedor** para **Streamer.bot (v1.0.7+)** con el comando **`!ai`**, interfaz nativa **WPF Dark-Mode multilingüe de 6 pestañas** (detecta automáticamente el idioma de Windows al iniciar), registro de cambios en vivo y actualizador de GitHub de doble canal (`stable` / `dev`).

---

## ✨ Características principales

- **🖥️ Interfaz WPF Dark-Mode multilingüe (6 pestañas):** Se abre automáticamente en el idioma de tu sistema Windows (`de`, `en`, `es`, `fr`, `pt-br`, `tr`, `nl`, `pl`; inglés por defecto). Al cambiar el idioma en la pestaña 3, la GUI cambia al instante y se guarda en `plugins\sbot_ai_chat\data\settings.json`. En modo `custom`, la GUI usa inglés y el chat usa tus textos personalizados.
- **🧠 Multiprovedor:** **Google Gemini** (nativo), **OpenAI**, **Anthropic Claude**, **OpenRouter**, **Groq**, **Ollama / LM Studio** local (100 % gratis) y cualquier API compatible con OpenAI.
- **🛡️ Protección de costes:** Límite diario de solicitudes, cooldowns global y por usuario, longitud máxima del prompt, límite de tokens de salida, permisos por rol, estadísticas (`!ai stats`) e interruptor de emergencia (`!ai off`).
- **🔐 Gestión segura de la clave API:** Guardada en `plugins\sbot_ai_chat\data\api_key.txt` o en `SBOT_AI_CHAT_API_KEY`, nunca en `settings.json` ni en exportaciones `.sb`.
- **🔊 Listo para TTS y Overlays:** Expone `%aiResponse%`, `%aiPrompt%`, `%aiProvider%`, `%aiModel%`, `%aiInputTokens%` y `%aiOutputTokens%`.

---

## 🚀 Inicio rápido

1. Abre **Streamer.bot** (v1.0.7+) → **Import** → pega el contenido de [`import.sb`](../import.sb) *(o copia el bloque desplegable en el [README principal](../README.md))*.
2. Ejecuta **`[AI Chat] - Settings GUI - Open GUI`** *(clic derecho → **Test Trigger**)* → pestaña **1. Proveedor y API**, guarda tu clave API (`💾 Clave`) y pulsa **`💾 Guardar`**.
3. Prueba en el chat: `!ai Explica en una frase por qué el cielo es azul.`

---

## 🎮 Comandos

| Comando | Permiso | Descripción |
| :--- | :--- | :--- |
| **`!ai <pregunta>`** | Configurable | Envía la pregunta a la IA y responde en el chat. |
| **`!ai`** / **`!ai help`** | Todos | Muestra la ayuda de uso. |
| **`!ai on`** / **`!ai off`** | Mod / Broadcaster | Activa o desactiva el bot al instante. |
| **`!ai reset`** / **`clear`** | Mod / Broadcaster | Borra la memoria de conversación. |
| **`!ai stats`** / **`status`** | Mod / Broadcaster | Muestra versión, estado, proveedor, modelo, peticiones diarias y tokens. |
| **`!ai resetlimit`** | **Solo Broadcaster** | Reinicia el contador diario de peticiones y tokens. |
| **`!aiUpdate [stable\|dev]`** | **Solo Broadcaster** | Busca actualizaciones en GitHub. |
| **`!aiGetUpdate [force] [full] [stable\|dev]`** | **Solo Broadcaster** | Descarga [`update.sb`](../update.sb) (o [`import.sb`](../import.sb) con `full`) con verificación SHA256. |

---

## 🔄 Actualizaciones y Licencia

- Usa [`update.sb`](../update.sb) para actualizaciones normales sin perder tu configuración ni tus triggers.
- Licencia: **Apache-2.0** — ver [LICENSE](../LICENSE).

🌐 **Idiomas:** [🇩🇪 Deutsch](README.de.md) · [🇬🇧 English](README.en.md) · [🇪🇸 Español](README.es.md) · [🇫🇷 Français](README.fr.md) · **🇧🇷 Português** · [🇹🇷 Türkçe](README.tr.md) · [🇳🇱 Nederlands](README.nl.md) · [🇵🇱 Polski](README.pl.md)

# 🤖 Streamer.bot AI Chat (`sbot_ai_chat`)

![Streamer.bot](https://img.shields.io/badge/Streamer.bot-v1.0.7%2B-blueviolet)
![C#](https://img.shields.io/badge/C%23-7.3%20%2F%20.NET%204.8-blue)
![Idiomas](https://img.shields.io/badge/Idiomas-8%20%2B%20custom-brightgreen)
![Version](https://img.shields.io/badge/Version-v1.2.0-0284c7)
![License](https://img.shields.io/badge/License-Apache--2.0-lightgrey)

> 🧩 **Dica:** Você também pode instalar e atualizar este plugin com 1 clique pelo **[Streamer.bot Plugin Center](https://github.com/neoshadow02/sbot_plugin_center)**.

Uma extensão segura e econômica de **chatbot de IA multiprovedor** para **Streamer.bot (v1.0.7+)** com o comando **`!ai`**, interface nativa **WPF Dark-Mode multilíngue com 6 abas** (detecção automática do idioma do Windows na primeira abertura), changelog ao vivo e atualizador GitHub de canal duplo (`stable` / `dev`).

---

## ✨ Destaques

- **🖥️ Interface WPF Dark-Mode multilíngue (6 abas):** Abre automaticamente no idioma do Windows (`de`, `en`, `es`, `fr`, `pt-br`, `tr`, `nl`, `pl`; inglês como padrão). Alterar o idioma na aba 3 atualiza a interface na hora e salva em `plugins\sbot_ai_chat\data\settings.json`. No modo `custom`, a GUI fica em inglês enquanto o chat usa seus textos personalizados.
- **🧠 Multiprovedor:** **Google Gemini** (nativo), **OpenAI**, **Anthropic Claude**, **OpenRouter**, **Groq**, **Ollama / LM Studio** local (100% gratuito) e qualquer endpoint compatível com OpenAI.
- **🛡️ Proteção de custos:** Limite diário de requisições, cooldowns global e por usuário, tamanho máximo do prompt, limite de tokens de saída, permissões por função, estatísticas (`!ai stats`) e desligamento rápido (`!ai off`).
- **🔐 Chave API segura:** Salva em `plugins\sbot_ai_chat\data\api_key.txt` ou `SBOT_AI_CHAT_API_KEY` — nunca em `settings.json` ou exportações `.sb`.
- **🔊 Pronto para TTS e Overlays:** Expõe `%aiResponse%`, `%aiPrompt%`, `%aiProvider%`, `%aiModel%`, `%aiInputTokens%` e `%aiOutputTokens%`.

---

## 🚀 Início rápido

1. Abra o **Streamer.bot** (v1.0.7+) → **Import** → cole o conteúdo de [`import.sb`](../import.sb) *(ou copie o bloco do [README principal](../README.md))*.
2. Execute **`[AI Chat] - Settings GUI - Open GUI`** *(botão direito → **Test Trigger**)* → aba **1. Provedor e API**, salve sua chave (`💾 Chave`) e clique em **`💾 Salvar`**.
3. Teste no chat: `!ai Explique em uma frase por que o céu é azul.`

---

## 🎮 Comandos

| Comando | Permissão | Descrição |
| :--- | :--- | :--- |
| **`!ai <pergunta>`** | Configurável | Envia a pergunta para a IA e responde no chat. |
| **`!ai`** / **`!ai help`** | Todos | Mostra ajuda rápida. |
| **`!ai on`** / **`!ai off`** | Mod / Broadcaster | Ativa ou desativa o bot imediatamente. |
| **`!ai reset`** / **`clear`** | Mod / Broadcaster | Limpa a memória de conversa. |
| **`!ai stats`** / **`status`** | Mod / Broadcaster | Mostra versão, status, provedor, modelo, pedidos diários e tokens. |
| **`!ai resetlimit`** | **Somente Broadcaster** | Zera os contadores diários. |
| **`!aiUpdate [stable\|dev]`** | **Somente Broadcaster** | Verifica atualizações no GitHub. |
| **`!aiGetUpdate [force] [full] [stable\|dev]`** | **Somente Broadcaster** | Baixa [`update.sb`](../update.sb) (ou [`import.sb`](../import.sb) com `full`) com verificação SHA256. |

---

## 🔄 Atualizações e Licença

- Use [`update.sb`](../update.sb) para atualizações regulares sem perder suas configurações ou triggers.
- Licença: **Apache-2.0** — veja [LICENSE](../LICENSE).

🌐 **Langues :** [🇩🇪 Deutsch](README.de.md) · [🇬🇧 English](README.en.md) · [🇪🇸 Español](README.es.md) · **🇫🇷 Français** · [🇧🇷 Português](README.pt-br.md) · [🇹🇷 Türkçe](README.tr.md) · [🇳🇱 Nederlands](README.nl.md) · [🇵🇱 Polski](README.pl.md)

# 🤖 Streamer.bot AI Chat (`sbot_ai_chat`)

![Streamer.bot](https://img.shields.io/badge/Streamer.bot-v1.0.7%2B-blueviolet)
![C#](https://img.shields.io/badge/C%23-7.3%20%2F%20.NET%204.8-blue)
![Langues](https://img.shields.io/badge/Langues-8%20%2B%20custom-brightgreen)
![Version](https://img.shields.io/badge/Version-v1.2.0-0284c7)
![License](https://img.shields.io/badge/License-Apache--2.0-lightgrey)

> 🧩 **Astuce :** Vous pouvez aussi installer et mettre à jour ce plugin en 1 clic via **[Streamer.bot Plugin Center](https://github.com/neoshadow02/sbot_plugin_center)**.

Une extension **chatbot IA multi-fournisseurs** sécurisée et économique pour **Streamer.bot (v1.0.7+)** avec la commande **`!ai`**, une interface **WPF Dark-Mode multilingue à 6 onglets** (détection automatique de la langue Windows au premier lancement), un changelog en direct et un système de mise à jour GitHub double canal (`stable` / `dev`).

---

## ✨ Points forts

- **🖥️ Interface WPF Dark-Mode multilingue (6 onglets) :** S'ouvre automatiquement dans la langue de Windows (`de`, `en`, `es`, `fr`, `pt-br`, `tr`, `nl`, `pl` ; anglais par défaut). Le changement de langue dans l'onglet 3 s'applique en direct et est sauvegardé dans `plugins\sbot_ai_chat\data\settings.json`. En mode `custom`, l'interface reste en anglais tandis que le chat utilise vos textes personnalisés.
- **🧠 Multi-fournisseurs :** **Google Gemini** (natif), **OpenAI**, **Anthropic Claude**, **OpenRouter**, **Groq**, **Ollama / LM Studio** en local (100 % gratuit) et tout fournisseur compatible OpenAI.
- **🛡️ Protection des coûts :** Limite quotidienne, cooldowns global et par utilisateur, longueur max. du prompt, limite de tokens en sortie, restriction par rôle, statistiques (`!ai stats`) et arrêt d'urgence (`!ai off`).
- **🔐 Clé API sécurisée :** Stockée dans `plugins\sbot_ai_chat\data\api_key.txt` ou `SBOT_AI_CHAT_API_KEY` — jamais dans `settings.json` ni dans les exports `.sb`.
- **🔊 Prêt pour TTS & Overlays :** Expose `%aiResponse%`, `%aiPrompt%`, `%aiProvider%`, `%aiModel%`, `%aiInputTokens%` et `%aiOutputTokens%`.

---

## 🚀 Démarrage rapide

1. Ouvrez **Streamer.bot** (v1.0.7+) → **Import** → collez le contenu de [`import.sb`](../import.sb) *(ou utilisez le bloc du [README principal](../README.md))*.
2. Lancez **`[AI Chat] - Settings GUI - Open GUI`** *(clic droit → **Test Trigger**)* → onglet **1. Fournisseur & API**, enregistrez votre clé API (`💾 Clé`) puis cliquez sur **`💾 Enregistrer`**.
3. Testez dans le chat : `!ai Explique en une phrase pourquoi le ciel est bleu.`

---

## 🎮 Commandes

| Commande | Permission | Description |
| :--- | :--- | :--- |
| **`!ai <question>`** | Configurable | Envoie la question à l'IA et publie la réponse dans le chat. |
| **`!ai`** / **`!ai help`** | Tous | Affiche l'aide rapide. |
| **`!ai on`** / **`!ai off`** | Mod / Broadcaster | Active ou désactive immédiatement le bot. |
| **`!ai reset`** / **`clear`** | Mod / Broadcaster | Efface la mémoire de conversation. |
| **`!ai stats`** / **`status`** | Mod / Broadcaster | Affiche la version, le statut, le fournisseur, le modèle et les quotas. |
| **`!ai resetlimit`** | **Broadcaster uniquement** | Réinitialise le compteur quotidien. |
| **`!aiUpdate [stable\|dev]`** | **Broadcaster uniquement** | Vérifie les mises à jour sur GitHub. |
| **`!aiGetUpdate [force] [full] [stable\|dev]`** | **Broadcaster uniquement** | Télécharge [`update.sb`](../update.sb) (ou [`import.sb`](../import.sb) avec `full`) avec vérification SHA256. |

---

## 🔄 Mises à jour & Licence

- Utilisez [`update.sb`](../update.sb) pour les mises à jour courantes sans perdre vos réglages ni vos déclencheurs.
- Licence : **Apache-2.0** — voir [LICENSE](../LICENSE).

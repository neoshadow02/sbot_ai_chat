🌐 **Diller:** [🇩🇪 Deutsch](README.de.md) · [🇬🇧 English](README.en.md) · [🇪🇸 Español](README.es.md) · [🇫🇷 Français](README.fr.md) · [🇧🇷 Português](README.pt-br.md) · **🇹🇷 Türkçe** · [🇳🇱 Nederlands](README.nl.md) · [🇵🇱 Polski](README.pl.md)

# 🤖 Streamer.bot AI Chat (`sbot_ai_chat`)

![Streamer.bot](https://img.shields.io/badge/Streamer.bot-v1.0.7%2B-blueviolet)
![C#](https://img.shields.io/badge/C%23-7.3%20%2F%20.NET%204.8-blue)
![Diller](https://img.shields.io/badge/Diller-8%20%2B%20custom-brightgreen)
![Version](https://img.shields.io/badge/Version-v1.2.0-0284c7)
![License](https://img.shields.io/badge/License-Apache--2.0-lightgrey)

> 🧩 **İpucu:** Bu eklentiyi **[Streamer.bot Plugin Center](https://github.com/neoshadow02/sbot_plugin_center)** üzerinden tek tıkla kurup güncelleyebilirsiniz.

**`!ai`** sohbet komutu, **6 sekmeli çok dilli karanlık mod WPF Ayarlar arayüzü** (ilk açılışta Windows dilini otomatik algılar), canlı değişiklik günlüğü ve çift kanallı GitHub güncelleyici (`stable` / `dev`) içeren **Streamer.bot (v1.0.7+)** için güvenli, maliyet kontrollü çoklu sağlayıcı yapay zeka sohbet eklentisi.

---

## ✨ Öne Çıkanlar

- **🖥️ Çok Dilli Karanlık Mod WPF Arayüzü (6 Sekme):** İlk açılışta Windows dilinde açılır (`de`, `en`, `es`, `fr`, `pt-br`, `tr`, `nl`, `pl`; varsayılan `en`). 3. sekmede dil değiştirildiğinde arayüz anında güncellenir ve `plugins\sbot_ai_chat\data\settings.json` dosyasına kaydedilir. `custom` modunda arayüz İngilizce kalır, sohbet mesajları özel metinlerinizi kullanır.
- **🧠 Çoklu Sağlayıcı:** Yerel **Google Gemini**, **OpenAI**, **Anthropic Claude**, **OpenRouter**, **Groq**, yerel **Ollama / LM Studio** (tamamen ücretsiz) ve OpenAI uyumlu tüm API'ler.
- **🛡️ Maliyet Koruması:** Günlük istek limiti, global/kullanıcı bekleme süreleri, maksimum istem uzunluğu, çıkış token limiti, rol izinleri, istatistikler (`!ai stats`) ve acil kapatma (`!ai off`).
- **🔐 Güvenli API Anahtarı:** `plugins\sbot_ai_chat\data\api_key.txt` veya `SBOT_AI_CHAT_API_KEY` içinde saklanır — asla `settings.json` veya `.sb` dışa aktarımlarında yer almaz.
- **🔊 TTS ve Overlay Hazır:** `%aiResponse%`, `%aiPrompt%`, `%aiProvider%`, `%aiModel%`, `%aiInputTokens%` ve `%aiOutputTokens%` argümanlarını sağlar.

---

## 🚀 Hızlı Başlangıç

1. **Streamer.bot** (v1.0.7+) → **Import** → [`import.sb`](../import.sb) içeriğini yapıştırın *(veya [ana README](../README.md) içindeki bloğu kopyalayın)*.
2. **`[AI Chat] - Settings GUI - Open GUI`** aksiyonunu çalıştırın *(sağ tık → **Test Trigger**)* → **1. Sağlayıcı & API** sekmesinde API anahtarınızı kaydedin (`💾 Anahtar`) ve **`💾 Kaydet`** tıklayın.
3. Sohbette test edin: `!ai Gökyüzünün neden mavi olduğunu tek cümlede açıkla.`

---

## 🎮 Komutlar

| Komut | Yetki | Açıklama |
| :--- | :--- | :--- |
| **`!ai <soru>`** | Yapılandırılabilir | Soruyu yapay zekaya gönderir ve yanıtı sohbette paylaşır. |
| **`!ai`** / **`!ai help`** | Herkes | Kısa kullanım yardımını gösterir. |
| **`!ai on`** / **`!ai off`** | Mod / Yayıncı | Botu anında açar veya kapatır. |
| **`!ai reset`** / **`clear`** | Mod / Yayıncı | Konuşma belleğini temizler. |
| **`!ai stats`** / **`status`** | Mod / Yayıncı | Sürüm, durum, sağlayıcı, model, günlük istek ve token bilgilerini gösterir. |
| **`!ai resetlimit`** | **Yalnızca Yayıncı** | Günlük istek ve token sayaçlarını sıfırlar. |
| **`!aiUpdate [stable\|dev]`** | **Yalnızca Yayıncı** | GitHub güncellemelerini kontrol eder. |
| **`!aiGetUpdate [force] [full] [stable\|dev]`** | **Yalnızca Yayıncı** | [`update.sb`](../update.sb) (veya `full` ile [`import.sb`](../import.sb)) dosyasını SHA256 doğrulamasıyla indirir. |

---

## 🔄 Güncellemeler ve Lisans

- Normal güncellemeler için [`update.sb`](../update.sb) kullanın; ayarlarınız ve tetikleyicileriniz korunur.
- Lisans: **Apache-2.0** — bkz. [LICENSE](../LICENSE).

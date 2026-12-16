# AI Soru-Cevap (RAG) Kurulumu

AI Asistan, belgelerdeki parçaları vektöre çevirir (embedding), soruya en yakın
parçaları bulur ve bir dil modeliyle bu parçalara dayanarak cevap üretir.

Varsayılan kurulum ücretsizdir ve bir şey indirmen gerekmez:
- **Cevap:** Google Gemini (`gemini-flash-latest`, ücretsiz katman, kredi kartı gerekmez)
- **Embedding:** Voyage AI (`voyage-4`, ücretsiz kullanım hakkı var)

İstersen cevap için yerel Ollama ya da Claude'a tek ayarla geçebilirsin (aşağıda).

## 1. Gemini anahtarı

1. https://aistudio.google.com/apikey adresine Google hesabınla gir.
2. **Create API key** ile anahtar oluştur.
3. Anahtarı ekle (koda veya `appsettings.json`'a yazılmaz):

```bash
cd backend/LifeVault.Api
dotnet user-secrets set "GEMINI_API_KEY" "AIza..."
```

Ücretsiz katmanın dakikalık ve günlük istek sınırı var ve Google'ın
sunucuları bazen yoğun olur (503) ya da geç cevap verir. Backend her denemede
en fazla `Ai:Gemini:TimeoutSeconds` (varsayılan 30) saniye bekler, tekrar dener,
olmazsa daha hafif yedek modele (`Ai:Gemini:FallbackModel`,
varsayılan `gemini-flash-lite-latest`) geçer. O da olmazsa
"AI servisi şu an yoğun" der; biraz bekleyip tekrar dene. Hız için Gemini'nin
"düşünme" modu kapalı gönderilir (model desteklemezse otomatik açık bırakılır). Ücretsiz katmanda Google
istekleri ürünlerini geliştirmek için kullanabilir, gizli belgelerle dikkatli ol.

## 2. Embedding anahtarı (Voyage)

Anahtar koda veya `appsettings.json`'a yazılmaz:

```bash
cd backend/LifeVault.Api
dotnet user-secrets set "VOYAGE_API_KEY" "pa-..."
```

Anahtar: https://dashboard.voyageai.com (API Keys).

**Tamamen yerel istersen** Voyage yerine Ollama da kullanılabilir:

```bash
ollama pull bge-m3
```

`appsettings.Development.json`:

```json
{ "Ai": { "Embeddings": { "Provider": "ollama", "Model": "bge-m3" } } }
```

multilingual-e5 kullanırsan `QueryPrefix` = `"query: "` ve
`DocumentPrefix` = `"passage: "` ayarla. Embedding modelini değiştirirsen
eski vektörler ilk soruda otomatik yeniden oluşturulur.

## 3. Veritabanı

```bash
dotnet ef database update
```

## Yerel model (Ollama) kullanmak

İnternetsiz ve tamamen ücretsiz çalışır ama yaklaşık 5 GB indirme gerekir.

```bash
ollama pull qwen3:8b
```

`appsettings.Development.json`:

```json
{ "Ai": { "ChatProvider": "ollama" } }
```

Zayıf bilgisayarda `"Ollama": { "ChatModel": "qwen3:4b" }` kullan.
Kurulum: https://ollama.com/download

## İleride Claude'a geçmek

```bash
dotnet user-secrets set "ANTHROPIC_API_KEY" "sk-ant-..."
```

`appsettings.Development.json`:

```json
{ "Ai": { "ChatProvider": "claude" } }
```

Varsayılan Claude modeli `claude-haiku-5-5` (`Ai:Claude:Model`).
Anahtar: https://platform.claude.com (API Keys).

## API

`POST /api/ai/ask` (giriş gerekli)

```json
{ "question": "Kira sözleşmem ne zaman bitiyor?",
  "history": [{ "role": "user", "content": "..." }, { "role": "assistant", "content": "..." }] }
```

Cevap:

```json
{ "answer": "... [1]",
  "sources": [{ "chunkId": 1, "documentId": 1, "documentName": "kira.docx",
                "chunkIndex": 0, "score": 0.81, "snippet": "..." }] }
```

Diğer ayarlar (`Ai` bölümü): `MaxAnswerTokens`, `TopK`, `MinSimilarity`.

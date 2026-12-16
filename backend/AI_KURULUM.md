# AI Soru-Cevap (RAG) Kurulumu

AI Asistan, belgelerdeki parçaları vektöre çevirir (embedding), soruya en yakın
parçaları bulur ve bir dil modeliyle bu parçalara dayanarak cevap üretir.

Varsayılan kurulum ücretsizdir:
- **Cevap:** Ollama ile bilgisayarında çalışan `qwen3:8b`
- **Embedding:** Voyage AI (`voyage-4`, ücretsiz kullanım hakkı var)

İleride Claude'a geçmek tek ayar değişikliği (aşağıda).

## 1. Ollama ve cevap modeli

1. https://ollama.com/download adresinden Ollama'yı indirip kur.
2. Modeli indir (yaklaşık 5 GB):

```bash
ollama pull qwen3:8b
```

3. Dene: `ollama run qwen3:8b "Merhaba, nasılsın?"`

Bilgisayarın zayıfsa (8 GB RAM gibi) `qwen3:4b` indir ve
`appsettings.Development.json` içinde `"Ai": { "Ollama": { "ChatModel": "qwen3:4b" } }` yaz.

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

# AI Soru-Cevap (RAG) Kurulumu

AI Asistan, belgelerdeki parçaları vektöre çevirir (embedding), soruya en yakın
parçaları bulur ve Claude Haiku 5.5 ile bu parçalara dayanarak cevap üretir.

## 1. Claude API anahtarı

Anahtar koda veya `appsettings.json`'a yazılmaz. Ortam değişkeni ya da
user-secrets kullan:

```bash
cd backend/LifeVault.Api
dotnet user-secrets set "ANTHROPIC_API_KEY" "sk-ant-..."
```

Anahtar: https://platform.claude.com (API Keys).

## 2. Embedding servisi (ikisinden biri)

**A) Voyage AI (varsayılan, bulut, Türkçe destekli)**

```bash
dotnet user-secrets set "VOYAGE_API_KEY" "pa-..."
```

**B) Ollama (yerel, ücretsiz, açık kaynak)**

```bash
ollama pull bge-m3
```

`appsettings.Development.json` içinde:

```json
{
  "Ai": {
    "Embeddings": { "Provider": "ollama", "Model": "bge-m3" }
  }
}
```

multilingual-e5 kullanırsan `QueryPrefix` = `"query: "` ve
`DocumentPrefix` = `"passage: "` ayarla.

Modeli değiştirirsen eski vektörler ilk soruda otomatik yeniden oluşturulur.

## 3. Veritabanı

```bash
dotnet ef database update
```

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

Ayarlar (`Ai` bölümü): `ChatModel`, `MaxAnswerTokens`, `TopK`, `MinSimilarity`.

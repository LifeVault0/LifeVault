namespace LifeVault.Api.Services.Ai;

// appsettings.json icindeki "Ai" bolumu.
public class AiOptions
{
    // Cevabi ureten model:
    // "gemini" (bulut, ucretsiz katman, indirme gerekmez),
    // "ollama" (yerel, ucretsiz, model indirilir) veya
    // "claude" (bulut, ucretli).
    public string ChatProvider { get; set; } = "gemini";

    // Cevabin en fazla token sayisi.
    public int MaxAnswerTokens { get; set; } = 2048;

    // Soruya en yakin kac belge parcasi kullanilacak.
    public int TopK { get; set; } = 4;

    // Bu benzerligin altindaki parcalar kullanilmaz (0-1).
    public double MinSimilarity { get; set; } = 0.2;

    public GeminiOptions Gemini { get; set; } = new();

    public ClaudeOptions Claude { get; set; } = new();

    public OllamaOptions Ollama { get; set; } = new();

    public EmbeddingOptions Embeddings { get; set; } = new();
}

public class GeminiOptions
{
    // Her zaman en guncel Flash modelini kullanan takma ad.
    public string Model { get; set; } = "gemini-flash-latest";

    // Ana model yogunsa denenecek daha hafif model.
    public string FallbackModel { get; set; } = "gemini-flash-lite-latest";

    // Tek bir denemede en fazla bekleme suresi (saniye).
    public int TimeoutSeconds { get; set; } = 30;

    public string BaseUrl { get; set; } =
        "https://generativelanguage.googleapis.com/v1beta";
}

public class ClaudeOptions
{
    public string Model { get; set; } = "claude-haiku-5-5";
}

public class OllamaOptions
{
    // Ollama sunucu adresi.
    public string Url { get; set; } = "http://localhost:11434";

    // Cevap modeli. Zayif bilgisayarda "qwen3:4b" dene.
    public string ChatModel { get; set; } = "qwen3:8b";
}

public class EmbeddingOptions
{
    // "voyage" (bulut, ucretsiz kullanim hakki var)
    // veya "ollama" (yerel, tamamen ucretsiz).
    public string Provider { get; set; } = "voyage";

    // Voyage: "voyage-4" / Ollama: ornegin "bge-m3"
    // veya "jeffh/intfloat-multilingual-e5-large".
    public string Model { get; set; } = "voyage-4";

    // multilingual-e5 gibi modeller metnin basina
    // "query: " ve "passage: " eki ister.
    public string QueryPrefix { get; set; } = string.Empty;

    public string DocumentPrefix { get; set; } = string.Empty;

    // Tek istekte gonderilecek en fazla parca.
    public int BatchSize { get; set; } = 64;
}

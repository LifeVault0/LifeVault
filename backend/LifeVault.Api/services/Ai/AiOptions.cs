namespace LifeVault.Api.Services.Ai;

// appsettings.json icindeki "Ai" bolumu.
public class AiOptions
{
    // Cevap ureten Claude modeli.
    public string ChatModel { get; set; } = "claude-haiku-5-5";

    // Cevabin en fazla token sayisi.
    public int MaxAnswerTokens { get; set; } = 2048;

    // Soruya en yakin kac belge parcasi kullanilacak.
    public int TopK { get; set; } = 6;

    // Bu benzerligin altindaki parcalar kullanilmaz (0-1).
    public double MinSimilarity { get; set; } = 0.2;

    public EmbeddingOptions Embeddings { get; set; } = new();
}

public class EmbeddingOptions
{
    // "voyage" (bulut, API anahtari ister)
    // veya "ollama" (yerel, ucretsiz, acik kaynak model).
    public string Provider { get; set; } = "voyage";

    // Voyage: "voyage-4" / Ollama: ornegin "bge-m3"
    // veya "jeffh/intfloat-multilingual-e5-large".
    public string Model { get; set; } = "voyage-4";

    // Ollama sunucu adresi.
    public string OllamaUrl { get; set; } = "http://localhost:11434";

    // multilingual-e5 gibi modeller metnin basina
    // "query: " ve "passage: " eki ister.
    public string QueryPrefix { get; set; } = string.Empty;

    public string DocumentPrefix { get; set; } = string.Empty;

    // Tek istekte gonderilecek en fazla parca.
    public int BatchSize { get; set; } = 64;
}

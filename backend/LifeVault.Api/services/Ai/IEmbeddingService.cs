namespace LifeVault.Api.Services.Ai;

// Metni anlamsal vektore ceviren servis.
public interface IEmbeddingService
{
    // Vektoru ureten modelin adi (veritabanina yazilir).
    string ModelName { get; }

    Task<List<float[]>> EmbedDocumentsAsync(
        IReadOnlyList<string> texts,
        CancellationToken ct = default);

    Task<float[]> EmbedQueryAsync(
        string text,
        CancellationToken ct = default);
}

public class EmbeddingNotConfiguredException(string message)
    : Exception(message);

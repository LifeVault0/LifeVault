namespace LifeVault.Api.Models;

public class DocumentChunk
{
    public int Id { get; set; }

    // Parcanin ait oldugu belge
    public int DocumentId { get; set; }

    public Document Document { get; set; } = null!;

    // Belgedeki parca sirasi: 0, 1, 2...
    public int ChunkIndex { get; set; }

    // Parcanin metni
    public string Content { get; set; } = string.Empty;

    // Parcanin anlamsal vektoru (AI arama icin).
    // Henuz olusturulmadiysa null.
    public float[]? Embedding { get; set; }

    // Vektoru ureten model. Model degisirse
    // parcalar yeniden vektore cevrilir.
    public string? EmbeddingModel { get; set; }
}

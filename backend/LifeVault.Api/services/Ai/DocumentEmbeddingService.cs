using LifeVault.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LifeVault.Api.Services.Ai;

// Belge parcalarini vektore cevirip veritabanina kaydeder.
public class DocumentEmbeddingService(
    LifeVaultDbContext db,
    IEmbeddingService embeddings,
    IOptions<AiOptions> options)
{
    private readonly int _batchSize =
        Math.Max(1, options.Value.Embeddings.BatchSize);

    // Kullanicinin vektoru olmayan (veya eski modelle
    // olusturulmus) parcalarini vektore cevirir.
    public async Task<int> EnsureEmbeddingsForUserAsync(
        string userId,
        CancellationToken ct = default)
    {
        var model = embeddings.ModelName;
        var updated = 0;

        while (true)
        {
            var batch = await db.DocumentChunks
                .Where(c => c.Document.UserId == userId)
                .Where(c => c.Embedding == null
                    || c.EmbeddingModel != model)
                .OrderBy(c => c.Id)
                .Take(_batchSize)
                .ToListAsync(ct);

            if (batch.Count == 0)
            {
                return updated;
            }

            var vectors = await embeddings.EmbedDocumentsAsync(
                batch.Select(c => c.Content).ToList(),
                ct);

            if (vectors.Count != batch.Count)
            {
                throw new InvalidOperationException(
                    "Embedding sayisi parca sayisiyla eslesmiyor.");
            }

            for (int i = 0; i < batch.Count; i++)
            {
                batch[i].Embedding = vectors[i];
                batch[i].EmbeddingModel = model;
            }

            await db.SaveChangesAsync(ct);
            updated += batch.Count;
        }
    }
}

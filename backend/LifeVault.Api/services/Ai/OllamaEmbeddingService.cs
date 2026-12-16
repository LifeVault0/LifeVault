using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace LifeVault.Api.Services.Ai;

// Yerelde calisan Ollama ile ucretsiz, acik kaynak
// embedding modeli (ornegin bge-m3 veya multilingual-e5).
public class OllamaEmbeddingService(
    HttpClient http,
    IOptions<AiOptions> options) : IEmbeddingService
{
    private readonly EmbeddingOptions _options = options.Value.Embeddings;

    public string ModelName => $"ollama:{_options.Model}";

    public Task<List<float[]>> EmbedDocumentsAsync(
        IReadOnlyList<string> texts,
        CancellationToken ct = default)
        => EmbedAsync(
            texts.Select(t => _options.DocumentPrefix + t).ToList(),
            ct);

    public async Task<float[]> EmbedQueryAsync(
        string text,
        CancellationToken ct = default)
        => (await EmbedAsync([_options.QueryPrefix + text], ct))[0];

    private async Task<List<float[]>> EmbedAsync(
        List<string> texts,
        CancellationToken ct)
    {
        var url = options.Value.Ollama.Url.TrimEnd('/') + "/api/embed";

        using var response = await http.PostAsJsonAsync(
            url,
            new { model = _options.Model, input = texts },
            ct);

        response.EnsureSuccessStatusCode();

        var body = await response.Content
            .ReadFromJsonAsync<OllamaResponse>(ct)
            ?? throw new InvalidOperationException(
                "Ollama bos cevap dondu.");

        return body.Embeddings;
    }

    private sealed record OllamaResponse(
        [property: JsonPropertyName("embeddings")] List<float[]> Embeddings);
}

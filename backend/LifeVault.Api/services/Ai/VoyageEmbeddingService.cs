using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace LifeVault.Api.Services.Ai;

// Voyage AI embedding API'si (cok dilli, Turkce destekli).
// Anahtar VOYAGE_API_KEY ortam degiskeninden okunur.
public class VoyageEmbeddingService(
    HttpClient http,
    IOptions<AiOptions> options,
    IConfiguration configuration) : IEmbeddingService
{
    private readonly EmbeddingOptions _options = options.Value.Embeddings;

    public string ModelName => $"voyage:{_options.Model}";

    public Task<List<float[]>> EmbedDocumentsAsync(
        IReadOnlyList<string> texts,
        CancellationToken ct = default)
        => EmbedAsync(texts, "document", ct);

    public async Task<float[]> EmbedQueryAsync(
        string text,
        CancellationToken ct = default)
        => (await EmbedAsync([text], "query", ct))[0];

    private async Task<List<float[]>> EmbedAsync(
        IReadOnlyList<string> texts,
        string inputType,
        CancellationToken ct)
    {
        var apiKey = configuration["VOYAGE_API_KEY"];

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new EmbeddingNotConfiguredException(
                "VOYAGE_API_KEY ayarlanmamis.");
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "https://api.voyageai.com/v1/embeddings")
        {
            Content = JsonContent.Create(new
            {
                input = texts,
                model = _options.Model,
                input_type = inputType
            })
        };

        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", apiKey);

        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();

        var body = await response.Content
            .ReadFromJsonAsync<VoyageResponse>(ct)
            ?? throw new InvalidOperationException(
                "Voyage bos cevap dondu.");

        return body.Data
            .OrderBy(d => d.Index)
            .Select(d => d.Embedding)
            .ToList();
    }

    private sealed record VoyageResponse(
        [property: JsonPropertyName("data")] List<VoyageItem> Data);

    private sealed record VoyageItem(
        [property: JsonPropertyName("index")] int Index,
        [property: JsonPropertyName("embedding")] float[] Embedding);
}

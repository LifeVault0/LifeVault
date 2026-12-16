using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace LifeVault.Api.Services.Ai;

// Google Gemini API ile cevap uretir (ucretsiz katman var).
// Anahtar GEMINI_API_KEY ortam degiskeninden okunur.
// Anahtar: https://aistudio.google.com/apikey
public class GeminiChatService(
    HttpClient http,
    IConfiguration configuration,
    IOptions<AiOptions> options,
    ILogger<GeminiChatService> logger) : IChatService
{
    private readonly AiOptions _options = options.Value;

    public async Task<string> CompleteAsync(
        string systemPrompt,
        IReadOnlyList<ChatTurn> messages,
        CancellationToken ct = default)
    {
        var apiKey = configuration["GEMINI_API_KEY"];

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new AiNotConfiguredException(
                "GEMINI_API_KEY ayarlanmamis.");
        }

        // Once ana model, yogunsa daha hafif yedek model denenir.
        var models = new[] { _options.Gemini.Model, _options.Gemini.FallbackModel }
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .Distinct()
            .ToList();

        foreach (var model in models)
        {
            for (int attempt = 1; attempt <= MaxAttemptsPerModel; attempt++)
            {
                // Her deneme icin ayri sure siniri.
                using var attemptCts =
                    CancellationTokenSource.CreateLinkedTokenSource(ct);
                attemptCts.CancelAfter(TimeSpan.FromSeconds(
                    Math.Max(5, _options.Gemini.TimeoutSeconds)));

                HttpResponseMessage response;

                try
                {
                    response = await SendAsync(
                        apiKey, model, systemPrompt, messages,
                        _disableThinking, attemptCts.Token);
                }
                catch (Exception ex) when (
                    !ct.IsCancellationRequested &&
                    (ex is OperationCanceledException ||
                     ex is HttpRequestException))
                {
                    // Zaman asimi veya baglanti kopmasi: gecici hata.
                    logger.LogWarning(
                        "Gemini cevap vermedi (model {Model}, deneme {Attempt}): {Error}",
                        model, attempt, ex.Message);

                    await WaitBeforeRetryAsync(attempt, ct);
                    continue;
                }

                using (response)
                {
                    if (response.IsSuccessStatusCode)
                    {
                        return await ReadTextAsync(response, ct);
                    }

                    var status = (int)response.StatusCode;

                    // Google'in hata mesajini loglara yaz (anahtar icermez).
                    var error = await response.Content.ReadAsStringAsync(ct);
                    logger.LogWarning(
                        "Gemini hatasi {Status} (model {Model}, deneme {Attempt}): {Error}",
                        status, model, attempt, error);

                    // Bazi modeller dusunmeyi kapatmayi desteklemez:
                    // ayarsiz tekrar dene.
                    if (status == 400 && _disableThinking &&
                        error.Contains("thinking", StringComparison.OrdinalIgnoreCase))
                    {
                        _disableThinking = false;
                        attempt--;
                        continue;
                    }

                    if (status is 400 or 401 or 403)
                    {
                        throw new AiNotConfiguredException(
                            "Gemini istegi reddetti. GEMINI_API_KEY " +
                            "ayarini kontrol et.");
                    }

                    if (status == 404)
                    {
                        // Model adi bulunamadi: yedek modeli dene.
                        break;
                    }

                    if (!IsTemporary(status))
                    {
                        response.EnsureSuccessStatusCode();
                    }
                }

                // Gecici hata (yogunluk / limit): biraz bekle, tekrar dene.
                await WaitBeforeRetryAsync(attempt, ct);
            }
        }

        throw new AiBusyException(
            "AI servisi şu an yoğun veya cevap vermiyor, " +
            "biraz sonra tekrar dene.");
    }

    private const int MaxAttemptsPerModel = 2;

    // Dusunme modu kapali = daha hizli ve kisa cevap.
    // Model desteklemezse ilk 400 hatasinda kapanir.
    private static volatile bool _disableThinking = true;

    private static Task WaitBeforeRetryAsync(
        int attempt,
        CancellationToken ct)
        => attempt < MaxAttemptsPerModel
            ? Task.Delay(TimeSpan.FromSeconds(attempt), ct)
            : Task.CompletedTask;

    // 429: limit, 500/502/503/504: Google tarafinda gecici sorun.
    private static bool IsTemporary(int status) =>
        status is 429 or 500 or 502 or 503 or 504;

    private async Task<HttpResponseMessage> SendAsync(
        string apiKey,
        string model,
        string systemPrompt,
        IReadOnlyList<ChatTurn> messages,
        bool disableThinking,
        CancellationToken ct)
    {
        var url =
            _options.Gemini.BaseUrl.TrimEnd('/') + "/models/" +
            Uri.EscapeDataString(model) +
            ":generateContent";

        object generationConfig = disableThinking
            ? new
            {
                temperature = 0.2,
                maxOutputTokens = _options.MaxAnswerTokens,
                thinkingConfig = new { thinkingBudget = 0 }
            }
            : new
            {
                temperature = 0.2,
                // Dusunme tokenlari da buna dahil, pay birak.
                maxOutputTokens = _options.MaxAnswerTokens * 4
            };

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(new
            {
                system_instruction = new
                {
                    parts = new[] { new { text = systemPrompt } }
                },
                // Gemini'de asistan rolu "model" olarak gecer.
                contents = messages.Select(m => new
                {
                    role = m.Role == "assistant" ? "model" : "user",
                    parts = new[] { new { text = m.Content } }
                }),
                generationConfig
            })
        };

        request.Headers.Add("x-goog-api-key", apiKey);

        return await http.SendAsync(request, ct);
    }

    private static async Task<string> ReadTextAsync(
        HttpResponseMessage response,
        CancellationToken ct)
    {
        var body = await response.Content
            .ReadFromJsonAsync<GeminiResponse>(ct)
            ?? throw new InvalidOperationException(
                "Gemini bos cevap dondu.");

        var parts = body.Candidates?.FirstOrDefault()?.Content?.Parts;

        return parts is null
            ? string.Empty
            : string.Join("", parts
                .Where(p => p.Thought != true)
                .Select(p => p.Text));
    }

    private sealed record GeminiResponse(
        [property: JsonPropertyName("candidates")] List<GeminiCandidate>? Candidates);

    private sealed record GeminiCandidate(
        [property: JsonPropertyName("content")] GeminiContent? Content);

    private sealed record GeminiContent(
        [property: JsonPropertyName("parts")] List<GeminiPart>? Parts);

    private sealed record GeminiPart(
        [property: JsonPropertyName("text")] string? Text,
        [property: JsonPropertyName("thought")] bool? Thought);
}

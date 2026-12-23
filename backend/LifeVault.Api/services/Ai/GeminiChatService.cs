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
        // Kopyalarken gelen bosluk/tirnaklari temizle.
        var apiKey = configuration["GEMINI_API_KEY"]?.Trim().Trim('"', '\'');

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

        string? lastError = null;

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
                    lastError = ex.Message;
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
                    logger.LogError(
                        "Gemini hatasi {Status} (model {Model}, deneme {Attempt}): {Error}",
                        status, model, attempt, error);

                    var googleMessage = ExtractErrorMessage(error);

                    // Bazi modeller dusunmeyi kapatmayi desteklemez:
                    // 400 gelirse bir kez ayarsiz tekrar dene.
                    if (status == 400 && _disableThinking &&
                        !IsKeyError(googleMessage))
                    {
                        _disableThinking = false;
                        attempt--;
                        continue;
                    }

                    if (status == 400 && IsKeyError(googleMessage) ||
                        status is 401 or 403)
                    {
                        throw new AiNotConfiguredException(
                            "Gemini API anahtarini kabul etmedi " +
                            $"({status}): {googleMessage}");
                    }

                    if (status == 400)
                    {
                        throw new AiNotConfiguredException(
                            $"Gemini istegi hatali buldu (400): {googleMessage}");
                    }

                    if (status == 404)
                    {
                        // Model adi bulunamadi: yedek modeli dene.
                        lastError = $"Model bulunamadi: {model}";
                        break;
                    }

                    lastError = $"{status}: {googleMessage}";

                    if (!IsTemporary(status))
                    {
                        response.EnsureSuccessStatusCode();
                    }
                }

                // Gecici hata (yogunluk / limit): biraz bekle, tekrar dene.
                await WaitBeforeRetryAsync(attempt, ct);
            }
        }

        if (lastError is not null && lastError.StartsWith("Model bulunamadi"))
        {
            throw new AiNotConfiguredException(
                "Gemini modeli bulunamadi. Ai:Gemini:Model ayarini kontrol et. " +
                lastError);
        }

        throw new AiBusyException(
            "AI servisi şu an yoğun veya cevap vermiyor, " +
            "biraz sonra tekrar dene.");
    }

    private const int MaxAttemptsPerModel = 2;

    // Google hata govdesinden sadece "message" alanini al.
    private static string ExtractErrorMessage(string body)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(body);
            var error = doc.RootElement.GetProperty("error");
            var message = error.TryGetProperty("message", out var m)
                ? m.GetString()
                : null;
            var reason = error.TryGetProperty("status", out var st)
                ? st.GetString()
                : null;
            return $"{reason} {message}".Trim();
        }
        catch
        {
            return body.Length > 300 ? body[..300] : body;
        }
    }

    private static bool IsKeyError(string message) =>
        message.Contains("API key", StringComparison.OrdinalIgnoreCase) ||
        message.Contains("API_KEY", StringComparison.OrdinalIgnoreCase);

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

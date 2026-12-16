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

        var url =
            _options.Gemini.BaseUrl.TrimEnd('/') + "/models/" +
            Uri.EscapeDataString(_options.Gemini.Model) +
            ":generateContent";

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
                generationConfig = new { temperature = 0.2 }
            })
        };

        request.Headers.Add("x-goog-api-key", apiKey);

        using var response = await http.SendAsync(request, ct);

        if ((int)response.StatusCode == 429)
        {
            throw new AiNotConfiguredException(
                "Gemini ucretsiz kullanim limiti doldu. " +
                "Biraz bekleyip tekrar dene.");
        }

        if (!response.IsSuccessStatusCode)
        {
            // Google'in hata mesajini loglara yaz (anahtar icermez).
            var error = await response.Content.ReadAsStringAsync(ct);
            logger.LogError(
                "Gemini hatasi {Status}: {Error}",
                (int)response.StatusCode,
                error);

            var status = (int)response.StatusCode;

            if (status is 400 or 401 or 403 or 404)
            {
                throw new AiNotConfiguredException(
                    "Gemini istegi reddetti. GEMINI_API_KEY ve " +
                    "Ai:Gemini:Model ayarini kontrol et.");
            }

            response.EnsureSuccessStatusCode();
        }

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

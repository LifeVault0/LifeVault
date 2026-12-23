using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace LifeVault.Api.Services.Ai;

// Yerelde calisan Ollama ile ucretsiz, acik kaynak
// dil modeli (ornegin qwen3:8b) kullanarak cevap uretir.
public class OllamaChatService(
    HttpClient http,
    IOptions<AiOptions> options) : IChatService
{
    private readonly AiOptions _options = options.Value;

    public async Task<string> CompleteAsync(
        string systemPrompt,
        IReadOnlyList<ChatTurn> messages,
        CancellationToken ct = default)
    {
        var url = _options.Ollama.Url.TrimEnd('/') + "/api/chat";

        var ollamaMessages = new List<object>
        {
            new { role = "system", content = systemPrompt }
        };

        ollamaMessages.AddRange(messages.Select(m =>
            (object)new { role = m.Role, content = m.Content }));

        using var response = await http.PostAsJsonAsync(
            url,
            new
            {
                model = _options.Ollama.ChatModel,
                messages = ollamaMessages,
                stream = false,
                // Qwen3 gibi modellerde "dusunme" modunu kapat:
                // daha hizli cevap verir.
                think = false,
                options = new
                {
                    temperature = 0.2,
                    num_predict = _options.MaxAnswerTokens,
                    // Belgeler + soru icin yeterli baglam.
                    num_ctx = 8192
                }
            },
            ct);

        response.EnsureSuccessStatusCode();

        var body = await response.Content
            .ReadFromJsonAsync<OllamaChatResponse>(ct)
            ?? throw new InvalidOperationException(
                "Ollama bos cevap dondu.");

        return body.Message?.Content ?? string.Empty;
    }

    private sealed record OllamaChatResponse(
        [property: JsonPropertyName("message")] OllamaMessage? Message);

    private sealed record OllamaMessage(
        [property: JsonPropertyName("content")] string? Content);
}

using Anthropic;
using Anthropic.Models.Messages;
using Microsoft.Extensions.Options;

namespace LifeVault.Api.Services.Ai;

// Claude API ile cevap uretir (ucretli).
// Anahtar ANTHROPIC_API_KEY ortam degiskeninden okunur.
public class ClaudeChatService(
    IConfiguration configuration,
    IOptions<AiOptions> options,
    ILogger<ClaudeChatService> logger) : IChatService
{
    private readonly AiOptions _options = options.Value;

    public async Task<string> CompleteAsync(
        string systemPrompt,
        IReadOnlyList<ChatTurn> messages,
        CancellationToken ct = default)
    {
        var apiKey = configuration["ANTHROPIC_API_KEY"];

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new AiNotConfiguredException(
                "ANTHROPIC_API_KEY ayarlanmamis.");
        }

        var claudeMessages = new List<MessageParam>();

        foreach (var turn in messages)
        {
            if (turn.Role == "assistant")
            {
                claudeMessages.Add(new AssistantMessageParam
                {
                    Content = turn.Content
                });
            }
            else
            {
                claudeMessages.Add(new UserMessageParam
                {
                    Content = turn.Content
                });
            }
        }

        AnthropicClient client = new() { ApiKey = apiKey };

        var response = await client.Messages.Create(
            new MessageCreateParams
            {
                Model = _options.Claude.Model,
                MaxTokens = _options.MaxAnswerTokens,
                System = systemPrompt,
                // Basit soru-cevap icin dusuk efor: hizli ve ucuz.
                OutputConfig = new OutputConfig { Effort = Effort.Low },
                Messages = claudeMessages
            },
            ct);

        if (response.StopReason == StopReason.Refusal)
        {
            logger.LogWarning("Claude soruyu cevaplamayi reddetti.");
            return "Üzgünüm, bu soruya cevap veremiyorum.";
        }

        return string.Join(
            "",
            response.Content
                .Select(b => b.Value)
                .OfType<TextBlock>()
                .Select(t => t.Text));
    }
}

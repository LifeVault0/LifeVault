namespace LifeVault.Api.Services.Ai;

// Cevap ureten dil modeli (Claude veya yerel Ollama).
public interface IChatService
{
    // messages: "user" / "assistant" sirali sohbet.
    // Son mesaj her zaman "user" olur.
    Task<string> CompleteAsync(
        string systemPrompt,
        IReadOnlyList<ChatTurn> messages,
        CancellationToken ct = default);
}

public class AiNotConfiguredException(string message)
    : Exception(message);

// Servis gecici olarak yogun veya limit doldu.
public class AiBusyException(string message)
    : Exception(message);

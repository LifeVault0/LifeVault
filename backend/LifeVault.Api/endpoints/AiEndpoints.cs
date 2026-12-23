using System.Security.Claims;
using LifeVault.Api.Services.Ai;
using Microsoft.AspNetCore.Identity;

namespace LifeVault.Api.Endpoints;

public record AskRequest(string? Question, List<ChatTurn>? History);

public static class AiEndpoints
{
    private const int MaxQuestionLength = 1000;
    private const int MaxHistoryTurns = 10;
    private const int MaxHistoryContentLength = 4000;

    public static void MapAiEndpoints(this WebApplication app)
    {
        var aiApi = app.MapGroup("/api/ai")
            .RequireAuthorization(policy =>
            {
                policy.AddAuthenticationSchemes(
                    IdentityConstants.BearerScheme);

                policy.RequireAuthenticatedUser();
            });

        // Belgelere dayanarak soruyu cevapla (RAG).
        aiApi.MapPost("/ask", async Task<IResult> (
            AskRequest request,
            ClaimsPrincipal user,
            RagService rag,
            ILogger<RagService> logger,
            CancellationToken ct) =>
        {
            var userId = user.FindFirstValue(
                ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userId))
            {
                return Results.Unauthorized();
            }

            var question = request.Question?.Trim();

            if (string.IsNullOrWhiteSpace(question))
            {
                return Results.BadRequest(new
                {
                    message = "Soru bos olamaz."
                });
            }

            if (question.Length > MaxQuestionLength)
            {
                return Results.BadRequest(new
                {
                    message = $"Soru en fazla {MaxQuestionLength} karakter olabilir."
                });
            }

            // Sadece son mesajlari al, rolleri dogrula.
            var history = (request.History ?? [])
                .Where(t => t is not null
                    && (t.Role == "user" || t.Role == "assistant")
                    && !string.IsNullOrWhiteSpace(t.Content))
                .TakeLast(MaxHistoryTurns)
                .Select(t => t with
                {
                    Content = t.Content.Length > MaxHistoryContentLength
                        ? t.Content[..MaxHistoryContentLength]
                        : t.Content
                })
                .ToList();

            // Claude sohbeti "user" mesajiyla baslatmali.
            while (history.Count > 0 && history[0].Role != "user")
            {
                history.RemoveAt(0);
            }

            try
            {
                var result = await rag.AskAsync(
                    userId, question, history, ct);

                return Results.Ok(new
                {
                    answer = result.Answer,
                    sources = result.Sources
                });
            }
            catch (Exception ex) when (
                ex is AiNotConfiguredException ||
                ex is EmbeddingNotConfiguredException)
            {
                logger.LogError(ex, "AI servisi yapilandirilmamis.");

                return Results.Problem(
                    title: "AI servisi hazir degil.",
                    detail: ex.Message,
                    statusCode: 503);
            }
            catch (AiBusyException ex)
            {
                logger.LogWarning(ex, "AI servisi yogun.");

                return Results.Problem(
                    title: "AI servisi yogun.",
                    detail: ex.Message,
                    statusCode: 503);
            }
            catch (Exception ex) when (
                ex is OperationCanceledException &&
                !ct.IsCancellationRequested)
            {
                // Embedding veya AI servisi zamaninda cevap vermedi.
                logger.LogWarning(ex, "AI servisi zaman asimina ugradi.");

                return Results.Problem(
                    title: "AI servisi yogun.",
                    detail: "AI servisi zamanında cevap vermedi, " +
                        "biraz sonra tekrar dene.",
                    statusCode: 504);
            }
            catch (HttpRequestException ex)
            {
                logger.LogError(ex, "AI servisine ulasilamadi.");

                return Results.Problem(
                    title: "AI servisi hazir degil.",
                    detail: "AI servisine ulasilamadi. API anahtarlari dogru mu? " +
                        "(Ollama seciliyse: Ollama calisiyor mu?)",
                    statusCode: 502);
            }
            catch (Anthropic.Exceptions.AnthropicException ex)
            {
                logger.LogError(ex, "Claude API hatasi.");

                return Results.Problem(
                    title: "AI cevap uretemedi.",
                    detail: "Claude API'ye ulasilamadi.",
                    statusCode: 502);
            }
        });
    }
}

using BankCore.Api.Infrastructure;
using Microsoft.AspNetCore.Http.HttpResults;

namespace BankCore.Api.Assistant;

public sealed record AssistantRequest(string Question, Guid? CustomerId);

public static class AssistantEndpoints
{
    public static void MapAssistant(this IEndpointRouteBuilder app)
    {
        app.MapPost("/assistant/ask", AskAsync)
            .RequireRateLimiting("ai")
            .WithTags("AI Assistant")
            .WithSummary("Ask about balances, statements and payments. Read-only, scoped to the tenant (and customer, if given).");
    }

    private static async Task<Results<Ok<AssistantAnswer>, ProblemHttpResult>> AskAsync(
        AssistantRequest request, HttpContext ctx, BankingToolsFactory factory, IBankAssistant assistant, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Question) || request.Question.Length > 1000)
            return TypedResults.Problem("The question must have between 1 and 1000 characters.", statusCode: StatusCodes.Status400BadRequest);

        var tools = factory.For(ctx.RequireTenantId(), request.CustomerId);
        return TypedResults.Ok(await assistant.AskAsync(request.Question.Trim(), tools, ct));
    }
}

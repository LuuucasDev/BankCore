using BankCore.Api.Domain.Errors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace BankCore.Api.Infrastructure;

public class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _logger;
    private readonly IWebHostEnvironment _env;

    public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger, IWebHostEnvironment env)
    {
        _next = next;
        _logger = logger;
        _env = env;
    }

    public async Task Invoke(HttpContext ctx)
    {
        try
        {
            await _next(ctx);
        }
        catch (DomainException ex)
        {
            ctx.Response.StatusCode = ex.StatusCode;
            ctx.Response.ContentType = "application/problem+json";

            var problem = new ProblemDetails
            {
                Status = ex.StatusCode,
                Title = ex.GetType().Name,
                Detail = ex.Message
            };

            await ctx.Response.WriteAsync(JsonSerializer.Serialize(problem));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception");

            ctx.Response.StatusCode = 500;
            ctx.Response.ContentType = "application/problem+json";

            // Pega o erro REAL do banco
            string? inner = ex.InnerException?.Message;

            // Se for DbUpdateException, quase sempre o erro bom está no InnerException
            if (ex is DbUpdateException dbex && dbex.InnerException != null)
                inner = dbex.InnerException.Message;

            var showDetails = _env.IsDevelopment(); // em prod você pode desligar isso

            var problem = new ProblemDetails
            {
                Status = 500,
                Title = "InternalServerError",
                Detail = showDetails
                    ? $"{ex.Message}\nINNER: {inner}"
                    : "Erro inesperado"
            };

            // StackTrace completo
            if (showDetails)
                problem.Extensions["stackTrace"] = ex.ToString();

            await ctx.Response.WriteAsync(JsonSerializer.Serialize(problem));
        }
    }
}

using System.Net;
using System.Text.Json;
using DevPath.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DevPath.Api.Middleware;

public class DomainException(string message, int statusCode = StatusCodes.Status400BadRequest) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (DomainException ex)
        {
            await WriteProblemAsync(context, ex.StatusCode, "Request error", ex.Message);
        }
        catch (EmailDeliveryException ex)
        {
            await WriteProblemAsync(context, ex.StatusCode, "Email delivery error", ex.Message);
        }
        catch (KeyNotFoundException ex)
        {
            await WriteProblemAsync(context, StatusCodes.Status404NotFound, "Resource not found", ex.Message);
        }
        catch (UnauthorizedAccessException ex)
        {
            await WriteProblemAsync(context, StatusCodes.Status401Unauthorized, "Unauthorized", ex.Message);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            logger.LogWarning(ex, "Concurrency conflict");
            await WriteProblemAsync(context, StatusCodes.Status409Conflict, "Concurrency conflict",
                "The record was modified by another operation. Refresh and try again.");
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Database update failed");
            var detail = ex.InnerException?.Message ?? ex.Message;
            var status = detail.Contains("duplicate", StringComparison.OrdinalIgnoreCase) ||
                         detail.Contains("unique", StringComparison.OrdinalIgnoreCase)
                ? StatusCodes.Status409Conflict
                : StatusCodes.Status400BadRequest;
            await WriteProblemAsync(context, status, "Database constraint error",
                status == StatusCodes.Status409Conflict
                    ? "A record with the same unique key already exists."
                    : "The database rejected this operation due to invalid references or constraints.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled server error");
            await WriteProblemAsync(context, (int)HttpStatusCode.InternalServerError, "Server error",
                "An unexpected error occurred while processing your request.");
        }
    }

    private static async Task WriteProblemAsync(HttpContext context, int statusCode, string title, string detail)
    {
        if (context.Response.HasStarted) return;
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };
        await context.Response.WriteAsync(JsonSerializer.Serialize(problem, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        }));
    }
}

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Tictactoe.Application.Common.Exceptions;

namespace Tictactoe.Api.Errors;

/// <summary>
/// Turns exceptions into problem details (GA-13 – GA-17). Known errors keep their own (safe) message;
/// anything unexpected is logged and answered with a generic 500 that reveals nothing internal.
/// </summary>
internal sealed class ApiExceptionHandler(IProblemDetailsService problemDetails, ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title, detail) = exception switch
        {
            GameNotFoundException e => (StatusCodes.Status404NotFound, "Game not found", e.Message),
            GameConcurrencyException e => (StatusCodes.Status409Conflict, "The game was changed by someone else", e.Message),
            InvalidRequestException e => (StatusCodes.Status400BadRequest, "Invalid request", e.Message),
            BadHttpRequestException e => (e.StatusCode, "Invalid request", "The request body or parameters could not be read."),
            BotUnavailableException e => (StatusCodes.Status503ServiceUnavailable, "Bot unavailable", e.Message),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred", (string?)null),
        };

        if (status >= 500 && exception is not BotUnavailableException)
            logger.LogError(exception, "Unhandled error for {Method} {Path}", http.Request.Method, http.Request.Path);

        http.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            Exception = exception,
            ProblemDetails = new ProblemDetails { Status = status, Title = title, Detail = detail },
        });
    }
}

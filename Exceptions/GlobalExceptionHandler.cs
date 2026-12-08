using Microsoft.AspNetCore.Diagnostics;

namespace Webshop.Exceptions;

public class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (statusCode, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Nem található"),
            BusinessRuleException => (StatusCodes.Status400BadRequest, "Érvénytelen művelet"),
            InvalidCredentialsException => (StatusCodes.Status401Unauthorized, "Sikertelen bejelentkezés"),
            _ => (StatusCodes.Status500InternalServerError, "Váratlan szerverhiba")
        };

        if (statusCode == StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Kezeletlen kivétel");
        }

        httpContext.Response.StatusCode = statusCode;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails =
            {
                Status = statusCode,
                Title = title,
                Detail = statusCode == StatusCodes.Status500InternalServerError ? null : exception.Message
            }
        });
    }
}

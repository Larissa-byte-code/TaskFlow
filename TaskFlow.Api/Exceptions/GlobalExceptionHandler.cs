using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace TaskFlow.Exceptions;

public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (status, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Ressource introuvable"),
            BusinessRuleException => (StatusCodes.Status400BadRequest, "Règle métier non respectée"),
            ForbiddenException => (StatusCodes.Status403Forbidden, "Accès refusé"),
            UnauthorizedException => (StatusCodes.Status401Unauthorized, "Authentification échouée"),   // <- NOUVELLE
            ConflictException => (StatusCodes.Status409Conflict, "Conflit"),                              // <- NOUVELLE
            _ => (StatusCodes.Status500InternalServerError, "Erreur interne du serveur")
        };

        if (status == StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Erreur non prévue");
        }

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = status == StatusCodes.Status500InternalServerError
                ? "Une erreur est survenue."
                : exception.Message
        };

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);

        return true;
    }
}
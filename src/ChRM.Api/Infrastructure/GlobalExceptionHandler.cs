using System.Text.Json;
using ChRM.Application.Common;
using ChRM.Domain.Common;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ChRM.Api.Infrastructure;

// Ukázka: centralizované zpracování chyb – výjimky ze všech vrstev → jednotné RFC 9457 ProblemDetails.
// Neočekávané chyby se zalogují (bez osobních údajů) a klient nikdy nedostane detaily.
internal sealed partial class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            // Klient zavřel spojení – není to chyba aplikace.
            httpContext.Response.StatusCode = 499;
            return true;
        }

        var problem = exception switch
        {
            ValidationException validation => CreateValidationProblem(validation),
            DomainException => Problem(StatusCodes.Status400BadRequest, "Porušeno pravidlo", exception.Message),
            NotFoundException => Problem(StatusCodes.Status404NotFound, "Nenalezeno", exception.Message),
            ForbiddenAccessException => Problem(StatusCodes.Status403Forbidden, "Přístup odepřen", exception.Message),
            ConflictException => Problem(StatusCodes.Status409Conflict, "Konflikt", exception.Message),
            DbUpdateConcurrencyException => Problem(
                StatusCodes.Status409Conflict, "Konflikt", "Záznam mezitím změnil někdo jiný. Načtěte ho znovu."),
            DbUpdateException { InnerException: SqlException { Number: 2601 or 2627 } } => Problem(
                StatusCodes.Status409Conflict, "Konflikt", "Záznam už existuje."),
            BadHttpRequestException bad => Problem(bad.StatusCode, "Neplatný požadavek", null),
            UnauthorizedAccessException => Problem(StatusCodes.Status401Unauthorized, "Nepřihlášen", null),
            _ => Problem(StatusCodes.Status500InternalServerError, "Neočekávaná chyba", null),
        };

        if (problem.Status == StatusCodes.Status500InternalServerError)
        {
            // Jen metoda a šablona cesty – žádné hodnoty z URL ani těla (mohou obsahovat osobní údaje).
            var endpoint = httpContext.Features.Get<IExceptionHandlerPathFeature>()?.Endpoint ?? httpContext.GetEndpoint();
            var route = (endpoint as RouteEndpoint)?.RoutePattern.RawText ?? "unknown";
            LogUnhandledException(logger, exception, httpContext.Request.Method, route);
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    private static ProblemDetails Problem(int status, string title, string? detail) =>
        new() { Status = status, Title = title, Detail = detail };

    private static ValidationProblemDetails CreateValidationProblem(ValidationException exception)
    {
        var errors = exception.Errors
            .GroupBy(error => JsonNamingPolicy.CamelCase.ConvertName(error.PropertyName))
            .ToDictionary(group => group.Key, group => group.Select(error => error.ErrorMessage).ToArray());

        return new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Neplatné údaje",
        };
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception while processing {Method} {Route}")]
    private static partial void LogUnhandledException(ILogger logger, Exception exception, string method, string route);
}

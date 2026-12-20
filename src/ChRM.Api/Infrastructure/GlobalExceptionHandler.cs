using System.Text.Json;
using ChRM.Application.Common;
using ChRM.Domain.Common;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;

namespace ChRM.Api.Infrastructure;

// Ukázka: centralizované zpracování chyb – výjimky ze všech vrstev → jednotné RFC 9457 ProblemDetails.
// Neočekávané chyby se zalogují (bez osobních údajů) a klient nikdy nedostane detaily.
internal sealed partial class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    /// <summary>MySQL ER_DUP_ENTRY – porušený unikátní index.</summary>
    private const int DuplicateKeyError = 1062;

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
            DomainException => Problem(StatusCodes.Status400BadRequest, L.T("Nelze provést", "Not allowed"), exception.Message),
            NotFoundException => Problem(StatusCodes.Status404NotFound, L.T("Nenalezeno", "Not found"), exception.Message),
            ForbiddenAccessException => Problem(StatusCodes.Status403Forbidden, L.T("Přístup odepřen", "Access denied"), exception.Message),
            ConflictException => Problem(StatusCodes.Status409Conflict, L.T("Konflikt", "Conflict"), exception.Message),
            DbUpdateConcurrencyException => Problem(
                StatusCodes.Status409Conflict,
                L.T("Konflikt", "Conflict"),
                L.T("Záznam mezitím změnil někdo jiný. Načti ho znovu.", "Someone else changed the record in the meantime. Reload it.")),
            DbUpdateException { InnerException: MySqlException { Number: DuplicateKeyError } } => Problem(
                StatusCodes.Status409Conflict, L.T("Konflikt", "Conflict"), L.T("Záznam už existuje.", "The record already exists.")),
            BadHttpRequestException bad => Problem(bad.StatusCode, L.T("Neplatný požadavek", "Bad request"), null),
            UnauthorizedAccessException => Problem(StatusCodes.Status401Unauthorized, L.T("Nepřihlášen", "Not signed in"), null),
            _ => Problem(StatusCodes.Status500InternalServerError, L.T("Neočekávaná chyba", "Unexpected error"), null),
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
            Title = L.T("Neplatné údaje", "Invalid data"),
        };
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception while processing {Method} {Route}")]
    private static partial void LogUnhandledException(ILogger logger, Exception exception, string method, string route);
}

using CloudVault.Application.Common.Exceptions;
using CloudVault.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace CloudVault.Api.Middleware;

public sealed partial class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;
    private readonly IHostEnvironment _environment;

    public GlobalExceptionHandler(
        ILogger<GlobalExceptionHandler> logger,
        IHostEnvironment environment)
    {
        _logger = logger;
        _environment = environment;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title, detail, code, errors) = MapException(exception);

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            LogUnhandledException(
                _logger,
                exception,
                httpContext.Request.Method,
                httpContext.Request.Path,
                httpContext.TraceIdentifier);
        }
        else
        {
            LogHandledException(
                _logger,
                statusCode,
                code,
                httpContext.Request.Method,
                httpContext.Request.Path,
                httpContext.TraceIdentifier);
        }

        ProblemDetails problemDetails = errors is not null
            ? new ValidationProblemDetails(errors.ToDictionary(k => k.Key, v => v.Value))
            {
                Status = statusCode,
                Title = title,
                Detail = detail,
                Instance = httpContext.Request.Path
            }
            : new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Detail = detail,
                Instance = httpContext.Request.Path
            };

        problemDetails.Type = $"https://httpstatuses.com/{statusCode}";
        problemDetails.Extensions["code"] = code;
        problemDetails.Extensions["traceId"] = httpContext.TraceIdentifier;

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);

        return true;
    }

    private (int StatusCode, string Title, string Detail, string Code, IReadOnlyDictionary<string, string[]>? Errors) MapException(Exception exception) =>
        exception switch
        {
            ValidationAppException validationEx => (
                validationEx.StatusCode,
                "Validation Failed",
                validationEx.Message,
                validationEx.Code,
                validationEx.Errors),
            AppException appEx => (
                appEx.StatusCode,
                GetTitleForStatus(appEx.StatusCode),
                appEx.Message,
                appEx.Code,
                null),
            StorageQuotaExceededException quotaEx => (
                StatusCodes.Status409Conflict,
                "Storage Quota Exceeded",
                quotaEx.Message,
                quotaEx.Code,
                null),
            DomainException domainEx => (
                StatusCodes.Status400BadRequest,
                "Domain Rule Violation",
                domainEx.Message,
                domainEx.Code,
                null),
            _ => (
                StatusCodes.Status500InternalServerError,
                "An unexpected error occurred.",
                _environment.IsDevelopment()
                    ? exception.Message
                    : "An internal server error occurred. Please contact support with the trace identifier.",
                "internal_error",
                null)
        };

    private static string GetTitleForStatus(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => "Bad Request",
        StatusCodes.Status401Unauthorized => "Unauthorized",
        StatusCodes.Status403Forbidden => "Forbidden",
        StatusCodes.Status404NotFound => "Not Found",
        StatusCodes.Status409Conflict => "Conflict",
        StatusCodes.Status429TooManyRequests => "Too Many Requests",
        _ => "Request Error"
    };

    [LoggerMessage(
        EventId = 1000,
        Level = LogLevel.Error,
        Message = "Unhandled exception occurred while processing {Method} {Path} (TraceId: {TraceId})")]
    private static partial void LogUnhandledException(
        ILogger logger,
        Exception exception,
        string method,
        PathString path,
        string traceId);

    [LoggerMessage(
        EventId = 1001,
        Level = LogLevel.Information,
        Message = "Handled application exception {StatusCode} ({Code}) for {Method} {Path} (TraceId: {TraceId})")]
    private static partial void LogHandledException(
        ILogger logger,
        int statusCode,
        string code,
        string method,
        PathString path,
        string traceId);
}

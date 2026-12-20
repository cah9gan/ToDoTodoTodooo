using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TimeManager.Domain.Exceptions;

namespace TimeManager.Api.Infrastructure;

/// <summary>
/// Преобразует доменные и системные исключения в единый формат ProblemDetails (RFC 7807).
/// </summary>
public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;
    private readonly IHostEnvironment _environment;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IHostEnvironment environment)
    {
        _logger = logger;
        _environment = environment;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ProblemDetails problem;

        switch (exception)
        {
            case AppException appEx:
                problem = new ProblemDetails
                {
                    Status = appEx.StatusCode,
                    Title = appEx.Title,
                    Detail = appEx.Message,
                    Instance = httpContext.Request.Path
                };
                problem.Extensions["code"] = appEx.ErrorCode;
                if (appEx.Errors is not null)
                {
                    problem.Extensions["errors"] = appEx.Errors;
                }

                break;

            case DbUpdateException dbEx:
                _logger.LogWarning(dbEx, "Database update conflict on {Path}", httpContext.Request.Path);
                problem = new ProblemDetails
                {
                    Status = StatusCodes.Status409Conflict,
                    Title = "Database conflict",
                    Detail = "The operation conflicted with existing data.",
                    Instance = httpContext.Request.Path
                };
                problem.Extensions["code"] = "db_conflict";
                break;

            default:
                _logger.LogError(exception, "Unhandled exception on {Path}", httpContext.Request.Path);
                problem = new ProblemDetails
                {
                    Status = StatusCodes.Status500InternalServerError,
                    Title = "Internal server error",
                    Detail = _environment.IsDevelopment()
                        ? exception.Message
                        : "An unexpected error occurred.",
                    Instance = httpContext.Request.Path
                };
                problem.Extensions["code"] = "internal_error";
                break;
        }

        problem.Extensions["traceId"] = httpContext.TraceIdentifier;
        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        httpContext.Response.ContentType = "application/problem+json";
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }
}

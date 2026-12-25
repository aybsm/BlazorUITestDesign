using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace BlazorUITestDesign.Api.Infrastructure;

/// <summary>
/// One place that turns exceptions into RFC 7807 problem details, so endpoints contain no try/catch.
/// Messages the procedures raise on purpose (THROW 50001-50004) go to the caller; anything else is logged
/// and answered with a plain message.
/// </summary>
public sealed class ApiExceptionHandler(IProblemDetailsService problems, ILogger<ApiExceptionHandler> log) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        var (status, detail) = exception switch
        {
            DatabaseNotConfiguredException e => (StatusCodes.Status503ServiceUnavailable, e.Message),
            // Request binding failed (no or broken JSON body, date=abc, ...). Development throws it; Production answers 400 itself.
            BadHttpRequestException e => (e.StatusCode, e.Message),
            // 50003 = nothing for that date or period; the procedure's own text, without the parameter name.
            SqlException { Number: 50003 } e => (StatusCodes.Status404NotFound, e.Message.Replace("@Date", "that date")),
            SqlException { Number: >= 50001 and <= 50099 } e => (StatusCodes.Status400BadRequest, e.Message),
            SqlException => (StatusCodes.Status503ServiceUnavailable, "The database call failed. See the API log."),
            OperationCanceledException when ct.IsCancellationRequested => (499, "The request was cancelled."),
            _ => (StatusCodes.Status500InternalServerError, "Unexpected error. See the API log."),
        };

        // The framework's own "unhandled exception" log is switched off in appsettings, so this is the one log line:
        // expected answers (bad input, no snapshot) as a short warning, real failures with the full exception.
        if (status >= 500) log.LogError(exception, "Request {Path} failed", http.Request.Path);
        else log.LogWarning("Request {Path} answered {Status}: {Detail}", http.Request.Path, status, detail);

        http.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            Exception = exception,
            ProblemDetails = new ProblemDetails { Status = status, Detail = detail },
        });
    }
}

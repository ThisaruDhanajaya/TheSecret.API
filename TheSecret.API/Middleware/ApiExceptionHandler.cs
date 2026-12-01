using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace TheSecret.API.Middleware;

public sealed class ApiExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var error = exception as ApiException;
        if (error is null && exception is DbUpdateException { InnerException: SqlException sql })
        {
            error = sql.Number switch
            {
                2601 or 2627 => ApiException.Conflict("A record with these unique values already exists."),
                547 => ApiException.Conflict("This record is referenced by another record, or a referenced record does not exist."),
                _ => null
            };
        }
        if (error is null)
        {
            var status = exception switch
            {
                KeyNotFoundException => 404,
                ArgumentException or System.ComponentModel.DataAnnotations.ValidationException => 400,
                UnauthorizedAccessException => 403,
                InvalidOperationException or DbUpdateConcurrencyException => 409,
                _ => 0
            };
            if (status == 0) return false;
            context.Response.StatusCode = status;
            await context.Response.WriteAsJsonAsync(new ProblemDetails { Status = status, Title = exception.Message }, cancellationToken);
            return true;
        }
        context.Response.StatusCode = error.StatusCode;
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = error.StatusCode, Title = error.Message
        }, cancellationToken);
        return true;
    }
}

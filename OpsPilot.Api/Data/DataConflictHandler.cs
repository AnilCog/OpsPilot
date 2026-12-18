using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
namespace OpsPilot.Api.Data;

public sealed class DataConflictHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        // EF may wrap a SQL deadlock in both DbUpdateException and InvalidOperationException.
        SqlException? sql = null;
        for (Exception? current = exception; current is not null; current = current.InnerException)
            if (current is SqlException found) { sql = found; break; }
        if (exception is not DbUpdateConcurrencyException && sql?.Number is not (1205 or 3960 or 547 or 2601 or 2627)) return false;
        context.Response.StatusCode = 409;
        await context.Response.WriteAsJsonAsync(new ProblemDetails { Status = 409, Title = "The data changed while saving. Reload the current record and try again." }, ct);
        return true;
    }
}


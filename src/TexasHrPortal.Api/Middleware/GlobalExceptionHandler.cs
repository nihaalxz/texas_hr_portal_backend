using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TexasHrPortal.Application.Exceptions;

namespace TexasHrPortal.Api.Middleware;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken ct)
    {
        var (status, title, detail) = exception switch
        {
            AccountsPortalApiException apiEx => (apiEx.StatusCode, "Accounts Portal Error", apiEx.Message),
            ArgumentException argEx => (400, "Bad Request", argEx.Message),
            _ => (500, "Internal Server Error", "An unexpected error occurred.")
        };

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail
        }, ct);

        return true;
    }
}

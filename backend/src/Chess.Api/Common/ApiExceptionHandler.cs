using Microsoft.AspNetCore.Diagnostics;

namespace Chess.Api.Common;

public class ApiExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is not ApiException api) return false;

        context.Response.StatusCode = api.Status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = { Status = api.Status, Title = api.Title, Detail = api.Detail }
        });
    }
}
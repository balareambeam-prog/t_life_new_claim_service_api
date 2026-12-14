using Microsoft.AspNetCore.Diagnostics;
using t_life_new_claim_service_api.Models.Domain;

namespace t_life_new_claim_service_api.Middleware
{
    /// <summary>Logs unhandled exceptions and returns a generic 500 (no exception details to the caller).</summary>
    public class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
    {
        public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            logger.LogError(exception, "Unhandled exception for {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);

            httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await httpContext.Response.WriteAsJsonAsync(new Response<string>
            {
                Success = false,
                Code = ResponseCodes.Failed,
                Message = "An unexpected error occurred.",
            }, cancellationToken);

            return true;
        }
    }
}

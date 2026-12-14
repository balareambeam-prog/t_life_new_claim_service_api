namespace t_life_new_claim_service_api.Middleware
{
    /// <summary>Response security headers (pentest baseline, as in t_life_new_web_site_api).</summary>
    public class SecurityHeadersMiddleware(RequestDelegate next)
    {
        public Task InvokeAsync(HttpContext context)
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            headers["Cross-Origin-Resource-Policy"] = "same-origin";
            headers["Cross-Origin-Opener-Policy"] = "same-origin";

            // Swagger UI needs inline script/style; everything else is JSON only.
            headers.ContentSecurityPolicy = context.Request.Path.StartsWithSegments("/swagger")
                ? "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:"
                : "default-src 'none'; frame-ancestors 'none'";

            return next(context);
        }
    }
}

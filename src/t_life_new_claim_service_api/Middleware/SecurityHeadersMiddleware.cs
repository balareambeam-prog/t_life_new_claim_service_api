namespace t_life_new_claim_service_api.Middleware
{
    /// <summary>Response security headers (pentest baseline, as in t_life_new_web_site_api).</summary>
    public class SecurityHeadersMiddleware(RequestDelegate next)
    {
        /// <summary>FCM test page (wwwroot/fcm-test), served only in Development.</summary>
        public const string FcmTestPagePath = "/fcm-test";

        public Task InvokeAsync(HttpContext context)
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            headers["Cross-Origin-Resource-Policy"] = "same-origin";
            headers["Cross-Origin-Opener-Policy"] = "same-origin";

            // Swagger UI needs inline script/style; the FCM test page (Development only) needs the Firebase SDK;
            // everything else is JSON only.
            if (context.Request.Path.StartsWithSegments("/swagger"))
            {
                headers.ContentSecurityPolicy = "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:";
            }
            else if (context.Request.Path.StartsWithSegments(FcmTestPagePath))
            {
                headers.ContentSecurityPolicy =
                    "default-src 'self'; script-src 'self' https://www.gstatic.com; style-src 'self' 'unsafe-inline'; " +
                    "img-src 'self' data: https:; connect-src 'self' https://*.googleapis.com; worker-src 'self'; frame-ancestors 'none'";
            }
            else
            {
                headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
            }

            return next(context);
        }
    }
}

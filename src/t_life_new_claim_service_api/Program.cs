using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Web;
using Microsoft.OpenApi;
using Serilog;
using t_life_new_claim_service_api.Data;
using t_life_new_claim_service_api.Middleware;
using t_life_new_claim_service_api.Models.Domain;
using t_life_new_claim_service_api.Options;
using t_life_new_claim_service_api.Queries.ApiLogs;
using t_life_new_claim_service_api.Queries.Notification;
using t_life_new_claim_service_api.Queries.Sms;
using t_life_new_claim_service_api.Security;
using t_life_new_claim_service_api.Services.ApiLogs;
using t_life_new_claim_service_api.Services.Notification;
using t_life_new_claim_service_api.Services.Sms;

// Console logger until configuration is loaded, so startup failures are still visible.
Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    var configuration = builder.Configuration;

    // ---------- Logging: Serilog -> console + Logs/t_life_claim_api-yyyyMMdd.txt (see "Serilog" in appsettings) ----------
    builder.Host.UseSerilog((context, services, logger) => logger
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext());

    // ---------- Options ----------
    builder.Services.AddOptions<SmsOptions>().BindConfiguration(SmsOptions.SectionName).ValidateDataAnnotations().ValidateOnStart();
    builder.Services.AddOptions<MessageOtpKeyOptions>().BindConfiguration(MessageOtpKeyOptions.SectionName).ValidateDataAnnotations().ValidateOnStart();
    builder.Services.AddOptions<ApiLoggingOptions>().BindConfiguration(ApiLoggingOptions.SectionName);
    builder.Services.AddOptions<SmsRateLimitOptions>().BindConfiguration(SmsRateLimitOptions.SectionName);
    builder.Services.AddOptions<FcmOptions>().BindConfiguration(FcmOptions.SectionName).ValidateDataAnnotations().ValidateOnStart();
    builder.Services.AddSingleton(TimeProvider.System);

    // ---------- EF Core ----------
    var connectionString = configuration.GetConnectionString("ClaimServiceDb");
    if (string.IsNullOrWhiteSpace(connectionString))
        throw new InvalidOperationException("ConnectionStrings:ClaimServiceDb is not configured.");

    builder.Services.AddDbContext<ClaimServiceDbContext>(options =>
    {
        options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(maxRetryCount: 3));
        if (builder.Environment.IsDevelopment())
            options.EnableDetailedErrors();
    });

    // ---------- Application services ----------
    builder.Services.AddScoped<IMessageOtpQuery, MessageOtpQuery>();
    builder.Services.AddScoped<ISmsLogQuery, SmsLogQuery>();
    builder.Services.AddScoped<IApiLogsQuery, ApiLogsQuery>();
    builder.Services.AddScoped<IMessageOtpService, MessageOtpService>();
    builder.Services.AddHttpClient<ISmsGatewayService, SmsGatewayService>((sp, client) =>
    {
        var sms = configuration.GetSection(SmsOptions.SectionName).Get<SmsOptions>() ?? new SmsOptions();
        client.Timeout = TimeSpan.FromSeconds(sms.TimeoutSeconds);
    });

    // FCM push notifications. The Firebase app is created on first use (see FcmClient).
    builder.Services.AddSingleton<IFcmClient, FcmClient>();
    builder.Services.AddScoped<INotificationLogQuery, NotificationLogQuery>();
    builder.Services.AddScoped<INotificationService, NotificationService>();

    builder.Services.AddSingleton<IApiLogQueue, ApiLogQueue>();
    builder.Services.AddHostedService<ApiLogBackgroundService>();

    // ---------- Authentication (Azure AD) ----------
    var authEnabled = configuration.GetValue("Authorization:Enabled", true);
    if (!authEnabled && !builder.Environment.IsDevelopment())
        throw new InvalidOperationException("Authorization:Enabled=false is only allowed in Development.");

    if (authEnabled)
        builder.Services.AddAuthentication().AddMicrosoftIdentityWebApi(configuration.GetSection("AzureAd"));

    var allowedRoles = configuration.GetSection("Authorization:AllowedRoles").Get<string[]>() ?? [];
    builder.Services.AddAuthorizationBuilder().AddPolicy(AuthPolicies.ClaimService, policy =>
    {
        policy.RequireAuthenticatedUser();
        if (allowedRoles.Length > 0)
            policy.RequireRole(allowedRoles);
    });

    // ---------- Rate limiting (per client IP) ----------
    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddPolicy(RateLimitPolicies.Sms, httpContext => PerIpLimiter(httpContext, SmsRateLimitOptions.SectionName, new SmsRateLimitOptions()));
        options.AddPolicy(RateLimitPolicies.Notification, httpContext =>
            PerIpLimiter(httpContext, SmsRateLimitOptions.NotificationSectionName, new SmsRateLimitOptions { PermitLimit = 60 }));

        RateLimitPartition<string> PerIpLimiter(HttpContext httpContext, string section, SmsRateLimitOptions defaults)
        {
            var limits = configuration.GetSection(section).Get<SmsRateLimitOptions>() ?? defaults;
            return RateLimitPartition.GetFixedWindowLimiter(
                httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limits.PermitLimit,
                    Window = TimeSpan.FromSeconds(limits.WindowSeconds),
                    QueueLimit = 0,
                });
        }
    });

    // Azure App Service / Application Gateway put the client IP in X-Forwarded-For.
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = 1;
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
    });

    // ---------- MVC, JSON (snake_case like t_life_new_web_site_api), validation ----------
    builder.Services.AddControllers()
        .AddJsonOptions(options =>
        {
            options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        })
        .ConfigureApiBehaviorOptions(options =>
        {
            options.InvalidModelStateResponseFactory = context => new BadRequestObjectResult(new Response<Dictionary<string, string[]>>
            {
                Success = false,
                Code = ResponseCodes.InvalidRequest,
                Message = "Validation failed.",
                Data = context.ModelState
                    .Where(x => x.Value?.Errors.Count > 0)
                    .ToDictionary(x => x.Key, x => x.Value!.Errors.Select(e => e.ErrorMessage).ToArray()),
            });
        });

    builder.Services.AddExceptionHandler<ApiExceptionHandler>();
    builder.Services.AddProblemDetails();
    builder.Services.AddHealthChecks().AddDbContextCheck<ClaimServiceDbContext>();

    // ---------- Swagger ----------
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        options.EnableAnnotations();
        options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, "t_life_new_claim_service_api.xml"));
        options.SwaggerDoc("v1", new OpenApiInfo
        {
            Title = $"t_life_new_claim_service_api ({builder.Environment.EnvironmentName})",
            Version = configuration["Version"] ?? "v1",
        });
        options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Azure AD access token",
        });
        options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = [],
        });
    });

    var app = builder.Build();

    if (configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ClaimServiceDbContext>().Database.MigrateAsync();
    }

    // ---------- Pipeline ----------
    app.UseForwardedHeaders();
    app.UseMiddleware<LoggingMiddleware>();   // first, so the 500 written by the exception handler is logged too
    app.UseExceptionHandler();
    app.UseMiddleware<SecurityHeadersMiddleware>();
    app.UseSerilogRequestLogging();

    if (!app.Environment.IsDevelopment())
        app.UseHsts();

    if (configuration.GetValue<bool>("IsSwagger"))
    {
        app.UseSwagger();
        app.UseSwaggerUI();
    }

    app.UseHttpsRedirection();

    // FCM test page / mock app (wwwroot/fcm-test): Development only, and never published (see csproj).
    if (app.Environment.IsDevelopment())
    {
        app.UseDefaultFiles();
        app.UseStaticFiles();
    }

    app.UseAuthentication();
    app.UseAuthorization();
    app.UseRateLimiter();

    var controllers = app.MapControllers();
    if (!authEnabled)
    {
        controllers.AllowAnonymous();
        app.Logger.LogWarning("Authorization is DISABLED (Authorization:Enabled=false). Development only.");
    }

    app.MapHealthChecks("/health").DisableRateLimiting();

    await app.RunAsync();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Host terminated unexpectedly");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

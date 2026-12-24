using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.RateLimiting;
using TaskFlow.Api.Constants;
using TaskFlow.Api.HealthChecks;
using TaskFlow.Api.Middleware;
using TaskFlow.Api.Tenancy;
using TaskFlow.Application;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// ---- Logging: structured JSON to the console, scopes included ----
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options => options.IncludeScopes = true);

// ---- MVC + OpenAPI ----
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ---- RFC 7807 problem details + global exception handling ----
// Specific handler first, generic fallback last (the chain stops at the first
// handler that returns true).
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// ---- Request logging (safe metadata only; never headers/body → no token leaks) ----
builder.Services.AddHttpLogging(options =>
{
    options.LoggingFields =
        HttpLoggingFields.RequestMethod |
        HttpLoggingFields.RequestPath |
        HttpLoggingFields.ResponseStatusCode |
        HttpLoggingFields.Duration;
});

// ---- CORS: only origins from configuration (empty = allow none) ----
var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
                  ?? Array.Empty<string>();
builder.Services.AddCors(options =>
{
    options.AddPolicy(ApiPolicies.Cors, policy =>
    {
        if (corsOrigins.Length > 0)
        {
            policy.WithOrigins(corsOrigins)
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        }
    });
});

// ---- Rate limiting ----
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // Global limit on every endpoint, partitioned by client IP.
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 100,
                Window = TimeSpan.FromMinutes(1),
            }));

    // Stricter named policy for auth/public endpoints, applied once they exist.
    options.AddFixedWindowLimiter(ApiPolicies.AuthRateLimit, limiter =>
    {
        limiter.PermitLimit = 10;
        limiter.Window = TimeSpan.FromMinutes(1);
    });
});

// ---- Health checks: readiness depends on the database ----
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database", tags: new[] { ApiPolicies.ReadyTag });

// Tenant context: the only source of the current TenantId (from token claims).
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantContext, HttpTenantContext>();

// Infrastructure: EF Core DbContext + tenancy/audit interceptor.
builder.Services.AddInfrastructure(builder.Configuration);

// Application: business services (e.g. projects) and boundary validators.
builder.Services.AddApplication();

var app = builder.Build();

// ---- HTTP pipeline (order matters) ----

// Turns unhandled exceptions into ProblemDetails; must be first to catch the rest.
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpLogging();
app.UseHttpsRedirection();

app.UseCors(ApiPolicies.Cors);
app.UseRateLimiter();

// UseAuthentication is added together with the auth services in a later step.
app.UseAuthorization();

app.MapControllers();

// Liveness: the process is up (no dependency checks).
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false })
    .DisableRateLimiting();

// Readiness: dependencies (the database) are reachable.
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(ApiPolicies.ReadyTag),
}).DisableRateLimiting();

app.Run();

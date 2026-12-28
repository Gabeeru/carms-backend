using CARMS.Api.Services;
using CARMS.Infrastructure.Data;
using CARMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// QuestPDF Community License (free under $1M annual revenue) — must be set before generating documents.
QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

builder.Services
    .AddControllers(options => options.Filters.Add<SpaHeaderFilter>())
    .AddJsonOptions(o =>
        o.JsonSerializerOptions.Converters.Add(
            new System.Text.Json.Serialization.JsonStringEnumConverter()));

// Learn more at https://learn.microsoft.com/aspnet/core/fundamentals/openapi
builder.Services.AddOpenApi(options =>
{
    // The generator emits int32 as ["integer","string"]; the SPA's codegen turns
    // that into `number | string`, which breaks typed ids. Collapse to integer.
    options.AddSchemaTransformer((schema, _, _) =>
    {
        if (schema.Type is not null && schema.Type.HasValue && (schema.Type.Value & Microsoft.OpenApi.JsonSchemaType.String) != 0
            && (schema.Type.Value & Microsoft.OpenApi.JsonSchemaType.Integer) != 0)
        {
            schema.Type = schema.Type.Value & ~Microsoft.OpenApi.JsonSchemaType.String;
        }
        return Task.CompletedTask;
    });
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<AuditInterceptor>();
builder.Services.AddSingleton<ExcelExportService>();
builder.Services.AddSingleton<PdfExportService>();
builder.Services.AddScoped<ReportService>();

builder.Services.AddDbContext<CARMSDbContext>((sp, options) =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default"))
           .AddInterceptors(sp.GetRequiredService<AuditInterceptor>()));

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
        // Brute-force hardening: 5 bad attempts locks the account for 15 minutes.
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddEntityFrameworkStores<CARMSDbContext>()
    .AddDefaultTokenProviders();

// Cookie auth tuned for an SPA: no redirects — the API answers 401/403 and the SPA decides.
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "CARMS.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    // Always Secure outside Development (production sits behind an HTTPS proxy).
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.LoginPath = "/auth/login"; // never hit directly; SPA shows the login screen
    options.Events.OnRedirectToLogin = ctx =>
    {
        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = ctx =>
    {
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});

builder.Services.AddAuthorization(options =>
{
    // Everything requires login by default.
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();

    // Write operations: Admin, Social Worker, Encoder (Viewer stays read-only).
    options.AddPolicy("Contributor", policy =>
        policy.RequireRole("Admin", "Social Worker", "Encoder"));
});

// Not load-bearing (SPA talks same-origin via proxy/rewrite) but kept for direct-origin access.
builder.Services.AddCors(options => options.AddPolicy("spa", policy => policy
    .WithOrigins("http://localhost:5173", "https://carms-web.vercel.app")
    .AllowCredentials()
    .AllowAnyHeader()
    .AllowAnyMethod()));

// Brute-force rate limiting: login attempts capped per client IP.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
        }));
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference();
}

app.UseCors("spa");

app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapGet("/health", async (CARMSDbContext db) =>
    await db.Database.CanConnectAsync()
        ? Results.Ok(new { status = "ok", database = "connected" })
        : Results.Problem("database unreachable"))
   .AllowAnonymous();

// Phase 0/1: apply migrations and seed master data at boot
using (var scope = app.Services.CreateScope())
{
    await DbInitializer.InitializeAsync(scope.ServiceProvider);
}

app.Run();

using System.Text;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using StokPlus.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using StokPlus.Application;
using StokPlus.Application.Auth;
using StokPlus.Domain.Entities;
using StokPlus.Infrastructure;
using StokPlus.Infrastructure.Security;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "StokPlus",
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"] ?? "StokPlusAdmin",
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"] ?? "change-me-change-me-change-me-000000")),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "StokPlus API", Version = "v1" });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Enter your JWT access token"
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        { new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }, Array.Empty<string>() }
    });
});

var app = builder.Build();

// --- Error handling: domain & validation errors → RFC 7807 ProblemDetails ---
app.UseExceptionHandler(err =>
{
    err.Run(async ctx =>
    {
        var feature = ctx.Features.Get<IExceptionHandlerFeature>();
        var ex = feature!.Error;
        (int code, string title, string detail) = ex switch
        {
            UnauthorizedAccessException => (401, "Unauthorized", "Unauthorized"),
            InsufficientStockException { } e => (409, "Insufficient stock", e.Message),
            ConcurrencyConflictException => (409, "Conflict", "The resource changed concurrently. Retry."),
            InvalidOrderTransitionException { } e => (409, "Invalid order transition", e.Message),
            KeyNotFoundException => (404, "Not found", "Resource not found."),
            InvalidOperationException { } e => (422, "Unprocessable", e.Message),
            ValidationException { } e => (400, "Validation failed", string.Join(" ", e.Errors.Select(x => x.ErrorMessage))),
            _ => (500, "Internal server error", "An unexpected error occurred.")
        };
        ctx.Response.StatusCode = code;
        ctx.Response.ContentType = "application/problem+json";
        await ctx.Response.WriteAsJsonAsync(new { type = $"https://httpstatuses.io/{code}", title, status = code, detail });
    });
});

app.UseSwagger();
app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "StokPlus API v1"));
app.UseAuthentication();

// --- Role-based authorization (the [Authorize] attribute is unavailable in this SDK's reference pack) ---
app.Use(async (ctx, next) =>
{
    var path = ctx.Request.Path.Value ?? string.Empty;
    var isApi = path.StartsWith("/api", StringComparison.OrdinalIgnoreCase);
    // Refresh must be public: clients arrive with an EXPIRED access token, so requiring a
    // valid JWT here would make the refresh flow unusable. The handler validates the token.
    var isPublic = path.StartsWith("/api/auth/login", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/api/auth/refresh", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/health", StringComparison.OrdinalIgnoreCase);

    if (isApi && !isPublic)
    {
        if (ctx.User.Identity?.IsAuthenticated != true)
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await ctx.Response.WriteAsJsonAsync(new { type = "https://httpstatuses.io/401", title = "Authentication required", status = 401 });
            return;
        }

        var role = ctx.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
        int rank = role switch { "Admin" => 3, "Manager" => 2, _ => 1 };

        // Manager+ areas: catalog writes, stock, customers writes, reports.
        bool isWrite = ctx.Request.Method is "POST" or "PUT" or "PATCH" or "DELETE";
        // CatalogController is routed at /api/{categories,suppliers,warehouses,products}.
        bool isCatalog = path.StartsWith("/api/categories", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/api/suppliers", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/api/warehouses", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/api/products", StringComparison.OrdinalIgnoreCase);
        int required = path.StartsWith("/api/users", StringComparison.OrdinalIgnoreCase) ? 3
            : path.StartsWith("/api/reports", StringComparison.OrdinalIgnoreCase) ? 2
            : (isCatalog || path.StartsWith("/api/stock", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/api/customers", StringComparison.OrdinalIgnoreCase)) && isWrite ? 2
            : 1;

        if (rank < required)
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            await ctx.Response.WriteAsJsonAsync(new { type = "https://httpstatuses.io/403", title = $"Role '{role ?? "none"}' is not allowed here", status = 403 });
            return;
        }
    }
    await next(ctx);
});

app.MapControllers();

// --- Health (responds even if the DB is down; reports degraded) ---
app.MapGet("/health", async (StokDbContext db) =>
{
    string dbStatus = "up";
    try { await db.Database.ExecuteSqlRawAsync("SELECT 1"); } catch { dbStatus = "down"; }
    var payload = new { status = dbStatus == "up" ? "healthy" : "degraded", db = dbStatus, timestamp = DateTime.UtcNow };
    return dbStatus == "up" ? Results.Ok(payload) : Results.Json(payload, statusCode: StatusCodes.Status503ServiceUnavailable);
});

// --- Migrate + seed at startup (best-effort; the API must boot without a DB) ---
try
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<StokDbContext>();
    var passwords = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
    if (db.Database.CanConnect())
    {
        db.Database.Migrate();
        await DbSeeder.SeedAsync(db, passwords, CancellationToken.None);
    }
}
catch (Exception ex)
{
    app.Logger.LogWarning(ex, "Startup migration/seed skipped (database unreachable).");
}

app.Run();

public partial class Program { }

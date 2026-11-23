using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using StokPlus.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using StokPlus.Api.Authorization;
using StokPlus.Application;
using StokPlus.Application.Auth;
using StokPlus.Domain.Entities;
using StokPlus.Domain.Enums;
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
        options.Events = new JwtBearerEvents
        {
            OnChallenge = async ctx =>
            {
                ctx.HandleResponse();
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await ctx.Response.WriteAsJsonAsync(new { type = "https://httpstatuses.io/401", title = "Authentication required", status = 401 });
            },
            OnForbidden = ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                var role = ctx.HttpContext.User.FindFirst(ClaimTypes.Role)?.Value ?? "none";
                return ctx.Response.WriteAsJsonAsync(new { type = "https://httpstatuses.io/403", title = $"Role '{role}' is not allowed here", status = 403 });
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    // Secure by default: every endpoint needs a valid JWT unless it opts out with [AllowAnonymous].
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    options.AddPolicy(Policies.ManagerOrAbove, p => p.RequireRole(nameof(UserRole.Manager), nameof(UserRole.Admin)));
    options.AddPolicy(Policies.AdminOnly, p => p.RequireRole(nameof(UserRole.Admin)));
});

// The admin SPA is served from its own origin (e.g. stokplus-admin.azurewebsites.net).
var corsOrigins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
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
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// --- Health (responds even if the DB is down; reports degraded) ---
app.MapGet("/health", async (StokDbContext db) =>
{
    string dbStatus = "up";
    try { await db.Database.ExecuteSqlRawAsync("SELECT 1"); } catch { dbStatus = "down"; }
    var payload = new { status = dbStatus == "up" ? "healthy" : "degraded", db = dbStatus, timestamp = DateTime.UtcNow };
    return dbStatus == "up" ? Results.Ok(payload) : Results.Json(payload, statusCode: StatusCodes.Status503ServiceUnavailable);
}).AllowAnonymous();

// --- Migrate + seed at startup (best-effort; the API must boot without a DB) ---
// Migrate() rather than a CanConnect() gate: CanConnect() is false until the database exists.
if (app.Configuration.GetValue("Database:MigrateOnStartup", true))
{
    try
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StokDbContext>();
        var passwords = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        db.Database.Migrate();
        await DbSeeder.SeedAsync(db, passwords, CancellationToken.None);
    }
    catch (Exception ex)
    {
        app.Logger.LogWarning(ex, "Startup migration/seed skipped (database unreachable).");
    }
}

app.Run();

public partial class Program { }

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StokPlus.Application.Abstractions;
using StokPlus.Infrastructure.Security;

namespace StokPlus.Infrastructure;

public static class InfrastructureServiceExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var cs = config.GetConnectionString("Default")
            ?? "Server=localhost,14330;Database=StokPlus;User Id=sa;Password=StokPlusPass123!;TrustServerCertificate=True";

        services.AddDbContext<StokDbContext>(opt => opt.UseSqlServer(cs));
        services.AddScoped<AppDbContext>(sp => sp.GetRequiredService<StokDbContext>());

        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<IClock, SystemClock>();
        return services;
    }
}

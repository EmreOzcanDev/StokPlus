using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace StokPlus.Infrastructure;

/// <summary>Used by `dotnet ef` tooling. Reads the connection string from the Api appsettings.</summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<StokDbContext>
{
    public StokDbContext CreateDbContext(string[] args)
    {
        var cs = Environment.GetEnvironmentVariable("STOK_CONNECTION_STRING")
                 ?? "Server=localhost,14330;Database=StokPlus;User Id=sa;Password=StokPlusPass123!;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<StokDbContext>()
            .UseSqlServer(cs)
            .Options;
        return new StokDbContext(options);
    }
}

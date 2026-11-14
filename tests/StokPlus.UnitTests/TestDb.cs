using Microsoft.EntityFrameworkCore;
using StokPlus.Infrastructure;

namespace StokPlus.UnitTests;

/// <summary>Shared InMemory database helper for handler unit tests.</summary>
public static class TestDb
{
    public static StokDbContext Create()
    {
        var options = new DbContextOptionsBuilder<StokDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        return new StokDbContext(options);
    }
}

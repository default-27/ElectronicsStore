using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using OnlineShop.BuildingBlocks.Infrastructure.Persistence;

namespace OnlineShop.Modules.Catalog.Infrastructure.Persistence;

/// <summary>Used only by <c>dotnet ef migrations</c>; it never connects to a database.</summary>
internal sealed class CatalogDbContextDesignTimeFactory : IDesignTimeDbContextFactory<CatalogDbContext>
{
    public CatalogDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<CatalogDbContext>()
            .UseNpgsql("Host=localhost;Database=design_time_only", npgsql => npgsql
                .MigrationsHistoryTable(PersistenceExtensions.MigrationsHistoryTable, CatalogDbContext.Schema))
            .Options);
}

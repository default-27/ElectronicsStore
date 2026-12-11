using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using OnlineShop.BuildingBlocks.Infrastructure.Persistence;

namespace OnlineShop.Modules.Accounts.Infrastructure.Persistence;

/// <summary>Used only by <c>dotnet ef migrations</c>; it never connects to a database.</summary>
internal sealed class AccountsDbContextDesignTimeFactory : IDesignTimeDbContextFactory<AccountsDbContext>
{
    public AccountsDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AccountsDbContext>()
            .UseNpgsql("Host=localhost;Database=design_time_only", npgsql => npgsql
                .MigrationsHistoryTable(PersistenceExtensions.MigrationsHistoryTable, AccountsDbContext.Schema))
            .Options);
}

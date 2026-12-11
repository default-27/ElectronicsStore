using Microsoft.EntityFrameworkCore;
using OnlineShop.BuildingBlocks.Infrastructure.Messaging;
using OnlineShop.BuildingBlocks.Infrastructure.Persistence;
using OnlineShop.Modules.Accounts.Domain.Addresses;
using OnlineShop.Modules.Accounts.Domain.Challenges;
using OnlineShop.Modules.Accounts.Domain.Sessions;
using OnlineShop.Modules.Accounts.Domain.Users;

namespace OnlineShop.Modules.Accounts.Infrastructure.Persistence;

/// <summary>Accounts-owned persistence: schema <c>accounts</c> plus the module's MassTransit Outbox/Inbox tables.</summary>
public sealed class AccountsDbContext(DbContextOptions<AccountsDbContext> options) : DbContext(options)
{
    public const string Schema = "accounts";

    public DbSet<User> Users => Set<User>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<UserSession> UserSessions => Set<UserSession>();

    public DbSet<VerificationChallenge> VerificationChallenges => Set<VerificationChallenge>();

    public DbSet<UserAddress> UserAddresses => Set<UserAddress>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AccountsDbContext).Assembly);
        modelBuilder.AddModuleOutboxTables(Schema);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.UseSnakeCaseNaming();
}

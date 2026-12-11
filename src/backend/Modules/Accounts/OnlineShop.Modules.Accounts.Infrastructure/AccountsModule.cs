using MassTransit;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using OnlineShop.BuildingBlocks.Infrastructure.Configuration;
using OnlineShop.BuildingBlocks.Infrastructure.Modules;
using OnlineShop.BuildingBlocks.Infrastructure.Persistence;
using OnlineShop.Modules.Accounts.Application;
using OnlineShop.Modules.Accounts.Application.Abstractions;
using OnlineShop.Modules.Accounts.Infrastructure.Messaging;
using OnlineShop.Modules.Accounts.Infrastructure.Persistence;
using OnlineShop.Modules.Accounts.Infrastructure.Persistence.Repositories;
using OnlineShop.Modules.Accounts.Infrastructure.Security;
using OnlineShop.Modules.Accounts.Presentation;
using OnlineShop.Modules.Accounts.Presentation.Security;

namespace OnlineShop.Modules.Accounts.Infrastructure;

/// <summary>Composition entry point for the Accounts module (schema "accounts").</summary>
public sealed class AccountsModule : IModule
{
    public string Name => "Accounts";

    public string Schema => AccountsDbContext.Schema;

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<AccountsDbContext>(Schema);

        services.AddValidatedOptions<AccountsOptions>(AccountsOptions.SectionName);
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<AccountsOptions>>().Value);
        services.AddValidatedOptions<PasswordHashingOptions>(PasswordHashingOptions.SectionName);
        services.TryAddSingleton(TimeProvider.System);

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IUserSessionRepository, UserSessionRepository>();
        services.AddScoped<IVerificationChallengeRepository, VerificationChallengeRepository>();
        services.AddScoped<IUserAddressRepository, UserAddressRepository>();
        services.AddScoped<IAccountsUnitOfWork, AccountsUnitOfWork>();
        services.AddScoped<IAccountsMessagePublisher, OutboxMessagePublisher>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<ISecretHasher, SecretHasher>();
        services.AddSingleton<ISecretGenerator, SecretGenerator>();

        foreach (var useCase in AccountsApplicationServices.UseCaseTypes)
        {
            services.AddScoped(useCase);
        }

        services.AddAccountsPresentation(configuration);
    }

    public void ConfigureMessaging(IBusRegistrationConfigurator bus)
    {
        ArgumentNullException.ThrowIfNull(bus);

        // Bus Outbox: messages published by Accounts use cases are stored in the same transaction
        // as the business change and delivered after commit.
        bus.AddEntityFrameworkOutbox<AccountsDbContext>(outbox =>
        {
            outbox.UsePostgres();
            outbox.UseBusOutbox();
        });

        bus.AddConsumer<GetUserAddressConsumer>();
    }

    public void MapEndpoints(IEndpointRouteBuilder api) => api.MapAccountsEndpoints();
}

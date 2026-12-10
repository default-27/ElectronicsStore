using MassTransit;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OnlineShop.BuildingBlocks.Infrastructure.Modules;
using OnlineShop.Modules.Accounts.Presentation;

namespace OnlineShop.Modules.Accounts.Infrastructure;

/// <summary>
/// Composition entry point for the Accounts module. Its feature phase registers the module's
/// DbContext (schema "accounts"), use cases, adapters and consumers here.
/// </summary>
public sealed class AccountsModule : IModule
{
    public string Name => "Accounts";

    public string Schema => "accounts";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void ConfigureMessaging(IBusRegistrationConfigurator bus)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder api) => api.MapAccountsEndpoints();
}

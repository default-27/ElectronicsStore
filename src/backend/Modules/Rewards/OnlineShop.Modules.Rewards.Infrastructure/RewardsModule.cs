using MassTransit;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OnlineShop.BuildingBlocks.Infrastructure.Modules;
using OnlineShop.Modules.Rewards.Presentation;

namespace OnlineShop.Modules.Rewards.Infrastructure;

/// <summary>
/// Composition entry point for the Rewards module. Its feature phase registers the module's
/// DbContext (schema "rewards"), use cases, adapters and consumers here.
/// </summary>
public sealed class RewardsModule : IModule
{
    public string Name => "Rewards";

    public string Schema => "rewards";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void ConfigureMessaging(IBusRegistrationConfigurator bus)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder api) => api.MapRewardsEndpoints();
}

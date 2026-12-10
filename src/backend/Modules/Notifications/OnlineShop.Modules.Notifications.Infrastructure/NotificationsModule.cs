using MassTransit;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OnlineShop.BuildingBlocks.Infrastructure.Modules;
using OnlineShop.Modules.Notifications.Presentation;

namespace OnlineShop.Modules.Notifications.Infrastructure;

/// <summary>
/// Composition entry point for the Notifications module. Its feature phase registers the module's
/// DbContext (schema "notifications"), use cases, adapters and consumers here.
/// </summary>
public sealed class NotificationsModule : IModule
{
    public string Name => "Notifications";

    public string Schema => "notifications";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void ConfigureMessaging(IBusRegistrationConfigurator bus)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder api) => api.MapNotificationsEndpoints();
}

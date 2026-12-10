using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using OnlineShop.BuildingBlocks.Infrastructure.Modules;

namespace OnlineShop.BuildingBlocks.Infrastructure.Messaging;

public static class MessagingExtensions
{
    /// <summary>
    /// Registers the MassTransit bus with the In-Memory transport (process-local and volatile:
    /// it does not prove durable delivery). Modules add their own consumers and EF Core
    /// Outbox/Inbox through <see cref="IModule.ConfigureMessaging"/> in their feature phase.
    /// </summary>
    public static IServiceCollection AddMessaging(this IServiceCollection services, IReadOnlyCollection<IModule> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);

        services.AddMassTransit(bus =>
        {
            bus.SetKebabCaseEndpointNameFormatter();

            foreach (var module in modules)
            {
                module.ConfigureMessaging(bus);
            }

            bus.UsingInMemory((context, transport) => transport.ConfigureEndpoints(context));
        });

        return services;
    }
}

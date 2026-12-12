using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using OnlineShop.BuildingBlocks.Infrastructure.Modules;

namespace OnlineShop.BuildingBlocks.Infrastructure.Messaging;

public static class MessagingExtensions
{
    /// <summary>Schema that holds every module's MassTransit Outbox/Inbox table set.</summary>
    public const string MessagingSchema = "messaging";

    /// <summary>Retries after the first attempt: three processing attempts in total.</summary>
    public const int ImmediateRetries = 2;

    /// <summary>
    /// Registers the MassTransit bus with the In-Memory transport (process-local and volatile:
    /// it does not prove durable delivery). Modules add their own consumers and EF Core
    /// Outbox/Inbox through <see cref="IModule.ConfigureMessaging"/>.
    /// </summary>
    public static IServiceCollection AddMessaging(this IServiceCollection services, IReadOnlyCollection<IModule> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);

        // Per-module Bus Outbox publishing (see ModuleBusOutbox<TDbContext>).
        services.AddScoped(typeof(ModuleBusOutbox<>));

        services.AddMassTransit(bus =>
        {
            bus.SetKebabCaseEndpointNameFormatter();

            // Three automatic processing attempts per failed message (initial + 2 retries).
            bus.AddConfigureEndpointsCallback((_, _, endpoint) =>
                endpoint.UseMessageRetry(retry => retry.Immediate(ImmediateRetries)));

            foreach (var module in modules)
            {
                module.ConfigureMessaging(bus);
            }

            bus.UsingInMemory((context, transport) => transport.ConfigureEndpoints(context));
        });

        return services;
    }
}

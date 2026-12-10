using MassTransit;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace OnlineShop.BuildingBlocks.Infrastructure.Modules;

/// <summary>
/// Composition contract implemented once per business module. The API host
/// registers every module through this interface; each module wires its own
/// Application, Infrastructure and Presentation services behind it.
/// </summary>
public interface IModule
{
    /// <summary>Module name, e.g. "Accounts".</summary>
    string Name { get; }

    /// <summary>PostgreSQL schema owned exclusively by this module, e.g. "accounts".</summary>
    string Schema { get; }

    /// <summary>Registers the module's services (use cases, DbContext, adapters).</summary>
    void AddServices(IServiceCollection services, IConfiguration configuration);

    /// <summary>Registers the module's MassTransit consumers and Outbox/Inbox configuration.</summary>
    void ConfigureMessaging(IBusRegistrationConfigurator bus);

    /// <summary>Maps the module's HTTP endpoints under the shared <c>/api</c> group.</summary>
    void MapEndpoints(IEndpointRouteBuilder api);
}

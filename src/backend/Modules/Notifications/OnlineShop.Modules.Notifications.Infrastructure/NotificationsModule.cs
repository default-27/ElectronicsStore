using MassTransit;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OnlineShop.BuildingBlocks.Infrastructure.Configuration;
using OnlineShop.BuildingBlocks.Infrastructure.Modules;
using OnlineShop.Modules.Notifications.Application;
using OnlineShop.Modules.Notifications.Infrastructure.Email;
using OnlineShop.Modules.Notifications.Infrastructure.Messaging;
using OnlineShop.Modules.Notifications.Presentation;

namespace OnlineShop.Modules.Notifications.Infrastructure;

/// <summary>
/// Composition entry point for the Notifications module. Phase 01 adds only the essential account
/// emails; the notifications schema, delivery records and preferences arrive with Phase 07.
/// </summary>
public sealed class NotificationsModule : IModule
{
    public string Name => "Notifications";

    public string Schema => "notifications";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddValidatedOptions<ResendOptions>(ResendOptions.SectionName);
        services.AddValidatedOptions<FrontendLinkOptions>(FrontendLinkOptions.SectionName);
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<FrontendLinkOptions>>().Value);
        services.AddSingleton<IEmailSender, ResendSandboxEmailSender>();
        services.AddScoped<AccountEmailService>();
    }

    public void ConfigureMessaging(IBusRegistrationConfigurator bus)
    {
        ArgumentNullException.ThrowIfNull(bus);
        bus.AddConsumer<SendEmailVerificationEmailConsumer>();
        bus.AddConsumer<SendEmailChangeVerificationEmailConsumer>();
        bus.AddConsumer<SendPasswordResetEmailConsumer>();
    }

    public void MapEndpoints(IEndpointRouteBuilder api) => api.MapNotificationsEndpoints();
}

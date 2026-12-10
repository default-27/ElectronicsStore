using Microsoft.AspNetCore.Routing;

namespace OnlineShop.Modules.Notifications.Presentation;

public static class NotificationsEndpoints
{
    /// <summary>Maps the Notifications HTTP API. Endpoints are added by the phase that implements the module.</summary>
    public static IEndpointRouteBuilder MapNotificationsEndpoints(this IEndpointRouteBuilder api) => api;
}

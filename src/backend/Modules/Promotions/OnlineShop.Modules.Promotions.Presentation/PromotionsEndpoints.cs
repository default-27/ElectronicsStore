using Microsoft.AspNetCore.Routing;

namespace OnlineShop.Modules.Promotions.Presentation;

public static class PromotionsEndpoints
{
    /// <summary>Maps the Promotions HTTP API. Endpoints are added by the phase that implements the module.</summary>
    public static IEndpointRouteBuilder MapPromotionsEndpoints(this IEndpointRouteBuilder api) => api;
}

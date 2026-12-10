using Microsoft.AspNetCore.Routing;

namespace OnlineShop.Modules.Rewards.Presentation;

public static class RewardsEndpoints
{
    /// <summary>Maps the Rewards HTTP API. Endpoints are added by the phase that implements the module.</summary>
    public static IEndpointRouteBuilder MapRewardsEndpoints(this IEndpointRouteBuilder api) => api;
}

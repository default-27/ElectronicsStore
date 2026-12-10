using Microsoft.AspNetCore.Routing;

namespace OnlineShop.Modules.Accounts.Presentation;

public static class AccountsEndpoints
{
    /// <summary>Maps the Accounts HTTP API. Endpoints are added by the phase that implements the module.</summary>
    public static IEndpointRouteBuilder MapAccountsEndpoints(this IEndpointRouteBuilder api) => api;
}

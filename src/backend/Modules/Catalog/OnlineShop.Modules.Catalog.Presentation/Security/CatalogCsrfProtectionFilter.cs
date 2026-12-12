using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace OnlineShop.Modules.Catalog.Presentation.Security;

/// <summary>
/// CSRF protection for the cookie-authenticated admin API: unsafe requests must send the antiforgery request
/// token (from GET /api/accounts/csrf) in the X-CSRF-TOKEN header, matching the antiforgery cookie. Same
/// behaviour as the Accounts filter, which is internal to that module.
/// </summary>
internal sealed class CatalogCsrfProtectionFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        var httpContext = context.HttpContext;
        if (HttpMethods.IsGet(httpContext.Request.Method) || HttpMethods.IsHead(httpContext.Request.Method)
            || HttpMethods.IsOptions(httpContext.Request.Method))
        {
            return await next(context).ConfigureAwait(false);
        }

        var antiforgery = httpContext.RequestServices.GetRequiredService<IAntiforgery>();
        if (!await antiforgery.IsRequestValidAsync(httpContext).ConfigureAwait(false))
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid CSRF token",
                detail: "The request is missing a valid CSRF token. Fetch a new token and retry.",
                extensions: new Dictionary<string, object?> { ["code"] = "csrf_invalid" });
        }

        return await next(context).ConfigureAwait(false);
    }
}

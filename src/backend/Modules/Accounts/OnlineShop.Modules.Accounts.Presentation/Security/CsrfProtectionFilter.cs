using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace OnlineShop.Modules.Accounts.Presentation.Security;

/// <summary>
/// CSRF protection for cookie authentication: unsafe requests must send the antiforgery request
/// token (from GET /api/accounts/csrf) in the X-CSRF-TOKEN header, matching the antiforgery cookie.
/// </summary>
internal sealed class CsrfProtectionFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var httpContext = context.HttpContext;
        if (HttpMethods.IsGet(httpContext.Request.Method) || HttpMethods.IsHead(httpContext.Request.Method)
            || HttpMethods.IsOptions(httpContext.Request.Method)
            || httpContext.GetEndpoint()?.Metadata.GetMetadata<SkipCsrfMetadata>() is not null)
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

/// <summary>Marks an endpoint protected by other means (SameSite=Strict, path-scoped cookie) instead of the CSRF header.</summary>
internal sealed class SkipCsrfMetadata;

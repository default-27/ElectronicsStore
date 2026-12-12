using System.Net;
using OnlineShop.Modules.Catalog.IntegrationTests.Infrastructure;

namespace OnlineShop.Modules.Catalog.IntegrationTests;

// Catalog administration is ADMIN-only, CSRF-protected, and the storefront is anonymous.
public sealed class AdminAuthorizationTests(CatalogTestApp app)
{
    [Fact]
    public async Task Anonymous_callers_get_401_from_admin_endpoints()
    {
        using var browser = app.NewBrowser();

        using var list = await browser.GetAsync($"{CatalogApi.Admin}/products");
        using var create = await browser.PostAsync($"{CatalogApi.Admin}/brands", new { name = "Nope" });

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
    }

    [Fact]
    public async Task Customers_get_403_from_admin_endpoints_and_nothing_is_written()
    {
        var customer = await Flows.CreateSignedInAccountAsync(app);
        var name = CatalogApi.Unique("Forbidden");

        using var response = await customer.Browser.PostAsync($"{CatalogApi.Admin}/brands", new { name });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0L, await app.Database.ScalarAsync<long>("SELECT count(*) FROM catalog.brands WHERE name = $1", name));
    }

    [Fact]
    public async Task Admin_writes_without_a_csrf_token_are_rejected()
    {
        var admin = await Flows.CreateSignedInAdminAsync(app);
        var name = CatalogApi.Unique("NoCsrf");

        using var response = await admin.Browser.SendAsync(HttpMethod.Post, $"{CatalogApi.Admin}/brands", new { name }, withCsrf: false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("csrf_invalid", await Browser.ProblemCodeAsync(response));
        Assert.Equal(0L, await app.Database.ScalarAsync<long>("SELECT count(*) FROM catalog.brands WHERE name = $1", name));
    }

    [Fact] // FR-CAT-001: browsing does not require authentication
    public async Task Storefront_reads_are_anonymous()
    {
        using var browser = app.NewBrowser();

        using var products = await browser.GetAsync("/api/catalog/products");
        using var categories = await browser.GetAsync("/api/catalog/categories");
        using var types = await browser.GetAsync("/api/catalog/product-types");

        Assert.Equal(HttpStatusCode.OK, products.StatusCode);
        Assert.Equal(HttpStatusCode.OK, categories.StatusCode);
        Assert.Equal(HttpStatusCode.OK, types.StatusCode);
    }
}

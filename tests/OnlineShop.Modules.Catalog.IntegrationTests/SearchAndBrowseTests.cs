using System.Net;
using System.Text.Json;
using OnlineShop.Modules.Catalog.IntegrationTests.Infrastructure;

namespace OnlineShop.Modules.Catalog.IntegrationTests;

public sealed class SearchAndBrowseTests(CatalogTestApp app)
{
    private async Task<JsonElement> SearchAsync(string query)
    {
        using var anonymous = app.NewBrowser();
        using var response = await anonymous.GetAsync($"/api/catalog/products?{query}");
        return await CatalogApi.ReadAsync(response, HttpStatusCode.OK);
    }

    private static string[] Slugs(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("slug").GetString()!).ToArray();

    [Fact] // FR-CAT-008: full-text search over name and description, ranked
    public async Task Text_search_matches_name_and_description_and_ranks_name_hits_first()
    {
        var admin = await app.AdminAsync();
        var token = $"zq{Guid.NewGuid():N}"[..14];
        var inName = await CatalogApi.CreatePublishedProductAsync(admin, name: $"{token} {token} speaker");
        var inDescription = await CatalogApi.CreatePublishedProductAsync(admin, description: $"Pairs well with a {token}.");
        var draft = await CatalogApi.CreateProductAsync(admin, name: $"{token} draft");

        var page = await SearchAsync($"q={token}");

        Assert.Equal([inName.Slug, inDescription.Slug], Slugs(page));
        Assert.DoesNotContain(draft.GetProperty("slug").GetString(), Slugs(page));
        Assert.Equal("relevance", page.GetProperty("sort").GetString());
        Assert.True(await app.Database.ScalarAsync<bool>(
            "SELECT search_vector @@ plainto_tsquery('english', $2) FROM catalog.products WHERE id = $1", inDescription.ProductId, token));
    }

    [Fact] // FR-CAT-007, FR-CAT-011: a category filter includes descendants; FR-CAT-012: price sort
    public async Task Category_filters_include_subcategories_and_sort_by_price()
    {
        var admin = await app.AdminAsync();
        var parent = await CatalogApi.CreateCategoryAsync(admin);
        var child = await CatalogApi.CreateCategoryAsync(admin, parent);
        var parentSlug = await app.Database.ScalarAsync<string>("SELECT slug FROM catalog.categories WHERE id = $1", parent);
        var cheap = await CatalogApi.CreatePublishedProductAsync(admin, categoryIds: [child], price: 19.99m);
        var pricey = await CatalogApi.CreatePublishedProductAsync(admin, categoryIds: [parent], price: 499m);

        var ascending = await SearchAsync($"category={parentSlug}&sort=price_asc");
        var descending = await SearchAsync($"category={parentSlug}&sort=price_desc");
        var bounded = await SearchAsync($"category={parentSlug}&minPrice=100&maxPrice=500");

        Assert.Equal([cheap.Slug, pricey.Slug], Slugs(ascending));
        Assert.Equal([pricey.Slug, cheap.Slug], Slugs(descending));
        Assert.Equal([pricey.Slug], Slugs(bounded));
        Assert.Equal(2, ascending.GetProperty("totalCount").GetInt32());
    }

    [Fact] // FR-CAT-010: JSONB specification and option filters
    public async Task Specification_and_option_filters_use_typed_containment()
    {
        var admin = await app.AdminAsync();
        var category = await CatalogApi.CreateCategoryAsync(admin);
        var slug = await app.Database.ScalarAsync<string>("SELECT slug FROM catalog.categories WHERE id = $1", category);

        var windows = await CatalogApi.CreateProductAsync(admin, "LAPTOP", new { cpu = "x", screen_size_in = 14, os = "windows" }, categoryIds: [category]);
        var windowsId = windows.GetProperty("productId").GetGuid();
        await CatalogApi.CreateVariantAsync(admin, windowsId, 900m, new { ram_gb = 16 });
        await CatalogApi.CreateVariantAsync(admin, windowsId, 1200m, new { ram_gb = 32 });
        await CatalogApi.PublishAsync(admin, windowsId);

        var mac = await CatalogApi.CreateProductAsync(admin, "LAPTOP", new { cpu = "x", screen_size_in = 14, os = "macos" }, categoryIds: [category]);
        var macId = mac.GetProperty("productId").GetGuid();
        await CatalogApi.CreateVariantAsync(admin, macId, 1500m, new { ram_gb = 16 });
        await CatalogApi.PublishAsync(admin, macId);

        Assert.Equal([windows.GetProperty("slug").GetString()], Slugs(await SearchAsync($"category={slug}&type=LAPTOP&spec.os=WINDOWS")));
        Assert.Equal([windows.GetProperty("slug").GetString()], Slugs(await SearchAsync($"category={slug}&type=LAPTOP&opt.ram_gb=32")));

        // Price and option conditions must hold for the same active variant: the 16 GB Windows laptop costs 900.
        Assert.Empty(Slugs(await SearchAsync($"category={slug}&type=LAPTOP&opt.ram_gb=16&minPrice=1000&maxPrice=1300")));

        using var anonymous = app.NewBrowser();
        using var untyped = await anonymous.GetAsync($"/api/catalog/products?spec.os=windows");
        Assert.Equal(HttpStatusCode.BadRequest, untyped.StatusCode);
        Assert.Equal("filter_invalid", await Browser.ProblemCodeAsync(untyped));
    }

    [Fact] // Pagination defaults to 20 and is capped at 50
    public async Task Page_size_is_bounded()
    {
        var admin = await app.AdminAsync();
        var category = await CatalogApi.CreateCategoryAsync(admin);
        var slug = await app.Database.ScalarAsync<string>("SELECT slug FROM catalog.categories WHERE id = $1", category);
        for (var i = 0; i < 3; i++)
        {
            await CatalogApi.CreatePublishedProductAsync(admin, categoryIds: [category]);
        }

        var first = await SearchAsync($"category={slug}&pageSize=2&page=1");
        var second = await SearchAsync($"category={slug}&pageSize=2&page=2");

        Assert.Equal(2, first.GetProperty("items").GetArrayLength());
        Assert.Single(second.GetProperty("items").EnumerateArray());
        Assert.Equal(3, first.GetProperty("totalCount").GetInt32());
        Assert.Empty(Slugs(first).Intersect(Slugs(second)));
        Assert.Equal(20, (await SearchAsync("")).GetProperty("pageSize").GetInt32());
        Assert.Equal(50, (await SearchAsync("pageSize=500")).GetProperty("pageSize").GetInt32());
    }

    [Fact] // FR-CAT-007: the breadcrumb is the path the customer navigated through, when the product is inside it
    public async Task Product_breadcrumb_follows_the_via_category()
    {
        var admin = await app.AdminAsync();
        var a = await CatalogApi.CreateCategoryAsync(admin);
        var b = await CatalogApi.CreateCategoryAsync(admin);
        var bChild = await CatalogApi.CreateCategoryAsync(admin, b);
        var bSlug = await app.Database.ScalarAsync<string>("SELECT slug FROM catalog.categories WHERE id = $1", b);
        var bChildSlug = await app.Database.ScalarAsync<string>("SELECT slug FROM catalog.categories WHERE id = $1", bChild);
        var product = await CatalogApi.CreatePublishedProductAsync(admin, categoryIds: [a, bChild]);

        var unrelated = await CatalogApi.CreateCategoryAsync(admin);
        var unrelatedSlug = await app.Database.ScalarAsync<string>("SELECT slug FROM catalog.categories WHERE id = $1", unrelated);

        Assert.Equal([bSlug], await BreadcrumbAsync(product.Slug, bSlug!));
        Assert.Equal([bSlug, bChildSlug], await BreadcrumbAsync(product.Slug, bChildSlug!));
        Assert.Empty(await BreadcrumbAsync(product.Slug, unrelatedSlug!)); // not reached through that category
    }

    private async Task<string?[]> BreadcrumbAsync(string slug, string via)
    {
        using var anonymous = app.NewBrowser();
        using var response = await anonymous.GetAsync($"/api/catalog/products/{slug}?via={via}");
        var detail = await CatalogApi.ReadAsync(response, HttpStatusCode.OK);
        return detail.GetProperty("breadcrumb").EnumerateArray().Select(c => c.GetProperty("slug").GetString()).ToArray();
    }

    [Fact] // HIDDEN categories leave the navigation tree
    public async Task Hidden_categories_are_not_in_the_public_tree()
    {
        var admin = await app.AdminAsync();
        var category = await CatalogApi.CreateCategoryAsync(admin);
        using (var hide = await admin.PostAsync($"{CatalogApi.Admin}/categories/{category}/status", new { status = "HIDDEN" }))
        {
            await CatalogApi.ReadAsync(hide, HttpStatusCode.OK);
        }

        using var anonymous = app.NewBrowser();
        using var response = await anonymous.GetAsync("/api/catalog/categories");
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.DoesNotContain(category.ToString(), body, StringComparison.OrdinalIgnoreCase);
    }
}

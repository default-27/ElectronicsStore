using System.Net;
using OnlineShop.Modules.Catalog.IntegrationTests.Infrastructure;

namespace OnlineShop.Modules.Catalog.IntegrationTests;

public sealed class ProductAdministrationTests(CatalogTestApp app)
{
    [Fact] // FR-ADMIN-PROD-001, FR-ADMIN-PROD-004
    public async Task Products_start_as_hidden_drafts_and_publish_only_with_an_active_variant()
    {
        var admin = await app.AdminAsync();
        var product = await CatalogApi.CreateProductAsync(admin);
        var productId = product.GetProperty("productId").GetGuid();
        var slug = product.GetProperty("slug").GetString();
        Assert.Equal("DRAFT", product.GetProperty("status").GetString());

        using (var early = await admin.PostAsync($"{CatalogApi.Admin}/products/{productId}/publish"))
        {
            Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
            Assert.Equal("product_requires_active_variant", await Browser.ProblemCodeAsync(early));
        }

        await CatalogApi.CreateVariantAsync(admin, productId, activate: false);
        using (var stillDraftVariant = await admin.PostAsync($"{CatalogApi.Admin}/products/{productId}/publish"))
        {
            Assert.Equal(HttpStatusCode.Conflict, stillDraftVariant.StatusCode);
        }

        using var anonymous = app.NewBrowser();
        using (var hidden = await anonymous.GetAsync($"/api/catalog/products/{slug}"))
        {
            Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        }

        await CatalogApi.CreateVariantAsync(admin, productId, optionValues: new { color = "Black" });
        await CatalogApi.PublishAsync(admin, productId);

        using var visible = await anonymous.GetAsync($"/api/catalog/products/{slug}");
        var detail = await CatalogApi.ReadAsync(visible, HttpStatusCode.OK);
        var variant = Assert.Single(detail.GetProperty("variants").EnumerateArray()); // only the ACTIVE variant is shown
        Assert.True(variant.GetProperty("isPurchasable").GetBoolean());
        Assert.Equal("UNKNOWN", variant.GetProperty("availability").GetProperty("status").GetString());
    }

    [Fact] // FR-ADMIN-PROD-005, FR-CAT-016: archive is soft and hides the product publicly
    public async Task Archived_products_disappear_from_the_storefront_but_stay_in_the_database()
    {
        var admin = await app.AdminAsync();
        var (productId, _, slug) = await CatalogApi.CreatePublishedProductAsync(admin);

        using (var archive = await admin.PostAsync($"{CatalogApi.Admin}/products/{productId}/archive"))
        {
            Assert.Equal("ARCHIVED", (await CatalogApi.ReadAsync(archive, HttpStatusCode.OK)).GetProperty("status").GetString());
        }

        using var anonymous = app.NewBrowser();
        using var detail = await anonymous.GetAsync($"/api/catalog/products/{slug}");
        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);
        Assert.Equal("ARCHIVED", await app.Database.ScalarAsync<string>("SELECT status FROM catalog.products WHERE id = $1", productId));
    }

    [Fact] // FR-CAT-004: SKUs are unique across the catalog, case-insensitively after normalization
    public async Task Duplicate_skus_are_rejected_with_a_conflict()
    {
        var admin = await app.AdminAsync();
        var first = (await CatalogApi.CreateProductAsync(admin)).GetProperty("productId").GetGuid();
        var second = (await CatalogApi.CreateProductAsync(admin)).GetProperty("productId").GetGuid();
        var sku = CatalogApi.Unique("DUP").ToUpperInvariant();
        await CatalogApi.CreateVariantAsync(admin, first, sku: sku);

        using var duplicate = await admin.PostAsync(
            $"{CatalogApi.Admin}/products/{second}/variants", new { sku = $"  {sku.ToLowerInvariant()} ", price = 10m });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("sku_taken", await Browser.ProblemCodeAsync(duplicate));
    }

    [Fact] // FR-CAT-002: one product, distinct option combinations
    public async Task Equivalent_option_combinations_on_one_product_are_rejected()
    {
        var admin = await app.AdminAsync();
        var productId = (await CatalogApi.CreateProductAsync(admin, "LAPTOP", new { cpu = "8-core", screen_size_in = 14 })).GetProperty("productId").GetGuid();
        await CatalogApi.CreateVariantAsync(admin, productId, optionValues: new { ram_gb = 16, storage_gb = 512 });

        using var duplicate = await admin.PostAsync(
            $"{CatalogApi.Admin}/products/{productId}/variants",
            new { sku = CatalogApi.Unique("SKU"), price = 10m, optionValues = new { storage_gb = 512, ram_gb = 16.0 } });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("option_combination_taken", await Browser.ProblemCodeAsync(duplicate));
    }

    [Fact] // FR-CAT-009: specifications are validated against the product type
    public async Task Invalid_specifications_return_a_validation_problem_naming_the_field()
    {
        var admin = await app.AdminAsync();

        using var response = await admin.PostAsync(
            $"{CatalogApi.Admin}/products",
            new { productTypeCode = "LAPTOP", name = CatalogApi.Unique("Bad"), specifications = new { cpu = "x", screen_size_in = 99 } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("specifications_out_of_range", await Browser.ProblemCodeAsync(response));
    }

    [Fact]
    public async Task Unknown_products_types_and_variants_are_reported_clearly()
    {
        var admin = await app.AdminAsync();

        using var unknownType = await admin.PostAsync($"{CatalogApi.Admin}/products", new { productTypeCode = "TOASTER", name = "T" });
        using var missingProduct = await admin.GetAsync($"{CatalogApi.Admin}/products/{Guid.NewGuid()}");
        using var missingVariant = await admin.PostAsync($"{CatalogApi.Admin}/products/{Guid.NewGuid()}/variants/{Guid.NewGuid()}/activate");

        Assert.Equal("product_type_unknown", await Browser.ProblemCodeAsync(unknownType));
        Assert.Equal(HttpStatusCode.NotFound, missingProduct.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingVariant.StatusCode);
    }

    [Fact] // Archived brands cannot be newly assigned (FR-ADMIN-PROD-003)
    public async Task Archived_brands_cannot_be_assigned_to_new_products()
    {
        var admin = await app.AdminAsync();
        var brandId = await CatalogApi.CreateBrandAsync(admin);
        using (var archive = await admin.PostAsync($"{CatalogApi.Admin}/brands/{brandId}/archive"))
        {
            await CatalogApi.ReadAsync(archive, HttpStatusCode.OK);
        }

        using var response = await admin.PostAsync($"{CatalogApi.Admin}/products", new { productTypeCode = "GENERIC", brandId, name = CatalogApi.Unique("P") });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("brand_not_active", await Browser.ProblemCodeAsync(response));
    }

    [Fact] // Brand names are unique after trimming and case folding
    public async Task Brand_names_are_unique_case_insensitively()
    {
        var admin = await app.AdminAsync();
        var name = CatalogApi.Unique("Brand");
        await CatalogApi.CreateBrandAsync(admin, name);

        using var duplicate = await admin.PostAsync($"{CatalogApi.Admin}/brands", new { name = $"  {name.ToUpperInvariant()}  ", slug = CatalogApi.Unique("other") });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Fact] // FR-CAT-007: moving a category under its own descendant is rejected
    public async Task Category_moves_that_create_a_cycle_are_rejected()
    {
        var admin = await app.AdminAsync();
        var root = await CatalogApi.CreateCategoryAsync(admin);
        var child = await CatalogApi.CreateCategoryAsync(admin, root);
        var slug = await app.Database.ScalarAsync<string>("SELECT slug FROM catalog.categories WHERE id = $1", root);

        using var response = await admin.PutAsync($"{CatalogApi.Admin}/categories/{root}", new { parentCategoryId = child, name = slug, slug });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("category_cycle", await Browser.ProblemCodeAsync(response));
    }
}

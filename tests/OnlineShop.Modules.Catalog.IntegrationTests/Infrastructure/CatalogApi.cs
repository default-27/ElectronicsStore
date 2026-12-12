using System.Net;
using System.Text.Json;

namespace OnlineShop.Modules.Catalog.IntegrationTests.Infrastructure;

/// <summary>Admin helpers that build catalog data through the public HTTP API.</summary>
public static class CatalogApi
{
    public const string Admin = "/api/catalog/admin";

    public static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}"[..Math.Min(prefix.Length + 13, 60)];

    public static async Task<JsonElement> ReadAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        ArgumentNullException.ThrowIfNull(response);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == expected, $"Expected {expected} but got {response.StatusCode}: {body}");
        using var json = JsonDocument.Parse(body);
        return json.RootElement.Clone();
    }

    public static async Task<Guid> CreateBrandAsync(Browser admin, string? name = null)
    {
        using var response = await admin.PostAsync($"{Admin}/brands", new { name = name ?? Unique("Brand") });
        return (await ReadAsync(response, HttpStatusCode.Created)).GetProperty("brandId").GetGuid();
    }

    public static async Task<Guid> CreateCategoryAsync(Browser admin, Guid? parentCategoryId = null, string? slug = null)
    {
        var name = slug ?? Unique("cat");
        using var response = await admin.PostAsync($"{Admin}/categories", new { parentCategoryId, name, slug = name });
        return (await ReadAsync(response, HttpStatusCode.Created)).GetProperty("categoryId").GetGuid();
    }

    public static async Task<JsonElement> CreateProductAsync(
        Browser admin,
        string type = "GENERIC",
        object? specifications = null,
        Guid? brandId = null,
        Guid[]? categoryIds = null,
        string? name = null,
        string? description = null)
    {
        using var response = await admin.PostAsync($"{Admin}/products", new
        {
            productTypeCode = type,
            brandId,
            name = name ?? Unique("Product"),
            description,
            specifications = specifications ?? new { },
            categoryIds,
        });
        return await ReadAsync(response, HttpStatusCode.Created);
    }

    public static async Task<Guid> CreateVariantAsync(
        Browser admin, Guid productId, decimal price = 99.99m, object? optionValues = null, string? sku = null, bool activate = true)
    {
        using var response = await admin.PostAsync(
            $"{Admin}/products/{productId}/variants",
            new { sku = sku ?? Unique("SKU"), price, optionValues = optionValues ?? new { } });
        var variantId = (await ReadAsync(response, HttpStatusCode.Created)).GetProperty("variantId").GetGuid();
        if (activate)
        {
            using var activated = await admin.PostAsync($"{Admin}/products/{productId}/variants/{variantId}/activate");
            await ReadAsync(activated, HttpStatusCode.OK);
        }

        return variantId;
    }

    public static async Task PublishAsync(Browser admin, Guid productId)
    {
        using var response = await admin.PostAsync($"{Admin}/products/{productId}/publish");
        await ReadAsync(response, HttpStatusCode.OK);
    }

    /// <summary>A published product with one active default variant.</summary>
    public static async Task<(Guid ProductId, Guid VariantId, string Slug)> CreatePublishedProductAsync(
        Browser admin,
        string type = "GENERIC",
        object? specifications = null,
        Guid[]? categoryIds = null,
        decimal price = 99.99m,
        string? name = null,
        string? description = null,
        Guid? brandId = null)
    {
        var product = await CreateProductAsync(admin, type, specifications, brandId, categoryIds, name, description);
        var productId = product.GetProperty("productId").GetGuid();
        var variantId = await CreateVariantAsync(admin, productId, price);
        await PublishAsync(admin, productId);
        return (productId, variantId, product.GetProperty("slug").GetString()!);
    }
}

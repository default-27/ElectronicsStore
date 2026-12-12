using Npgsql;
using OnlineShop.Modules.Catalog.IntegrationTests.Infrastructure;

namespace OnlineShop.Modules.Catalog.IntegrationTests;

// The database is the last line of defence: constraints hold even for writes that bypass the domain model.
public sealed class SchemaConstraintTests(CatalogTestApp app)
{
    private async Task<string> ViolationAsync(string sql, params object[] parameters)
    {
        var error = await Assert.ThrowsAsync<PostgresException>(() => app.Database.ExecuteAsync(sql, parameters));
        return error.ConstraintName ?? error.SqlState;
    }

    private async Task<(Guid ProductId, Guid VariantId)> NewVariantAsync()
    {
        var admin = await app.AdminAsync();
        var productId = (await CatalogApi.CreateProductAsync(admin)).GetProperty("productId").GetGuid();
        var variantId = await CatalogApi.CreateVariantAsync(admin, productId, activate: false);
        return (productId, variantId);
    }

    [Fact]
    public async Task Prices_must_be_positive()
    {
        var (_, variantId) = await NewVariantAsync();

        Assert.Equal("ck_product_variants_price_positive", await ViolationAsync("UPDATE catalog.product_variants SET price = 0 WHERE id = $1", variantId));
    }

    [Fact]
    public async Task Skus_must_be_unique_and_normalized()
    {
        var (_, first) = await NewVariantAsync();
        var (_, second) = await NewVariantAsync();
        var sku = await app.Database.ScalarAsync<string>("SELECT sku FROM catalog.product_variants WHERE id = $1", first);

        Assert.Equal("ux_product_variants_sku", await ViolationAsync("UPDATE catalog.product_variants SET sku = $1 WHERE id = $2", sku!, second));
        Assert.Equal("ck_product_variants_sku_normalized", await ViolationAsync("UPDATE catalog.product_variants SET sku = 'lower' WHERE id = $1", second));
    }

    [Fact]
    public async Task Json_documents_must_be_objects()
    {
        var (productId, variantId) = await NewVariantAsync();

        Assert.Equal("ck_product_variants_option_values_object", await ViolationAsync("UPDATE catalog.product_variants SET option_values = '[]' WHERE id = $1", variantId));
        Assert.Equal("ck_products_specifications_object", await ViolationAsync("UPDATE catalog.products SET specifications = '1' WHERE id = $1", productId));
    }

    [Fact] // Variant-specific media must belong to a variant of the same product (composite FK)
    public async Task Media_cannot_reference_another_products_variant()
    {
        var (productA, _) = await NewVariantAsync();
        var (_, variantOfB) = await NewVariantAsync();

        var constraint = await ViolationAsync(
            """
            INSERT INTO catalog.product_media (id, product_id, variant_id, storage_key, mime_type, file_size_bytes, status, created_at, updated_at)
            VALUES (gen_random_uuid(), $1, $2, $3, 'image/jpeg', 10, 'ACTIVE', now(), now())
            """,
            productA,
            variantOfB,
            $"k/{Guid.NewGuid()}");

        Assert.Equal("fk_product_media_product_variants_product_id_variant_id", constraint);
    }

    [Fact] // At most one ACTIVE primary image per product gallery
    public async Task Only_one_active_shared_primary_image_is_allowed()
    {
        var (productId, _) = await NewVariantAsync();
        const string Insert = """
            INSERT INTO catalog.product_media (id, product_id, storage_key, mime_type, file_size_bytes, is_primary, status, created_at, updated_at)
            VALUES (gen_random_uuid(), $1, $2, 'image/jpeg', 10, true, 'ACTIVE', now(), now())
            """;
        await app.Database.ExecuteAsync(Insert, productId, $"k/{Guid.NewGuid()}");

        Assert.Equal("ux_product_media_product_primary", await ViolationAsync(Insert, productId, $"k/{Guid.NewGuid()}"));
    }

    [Fact]
    public async Task Brand_and_status_values_are_constrained()
    {
        var admin = await app.AdminAsync();
        var name = CatalogApi.Unique("Brand");
        await CatalogApi.CreateBrandAsync(admin, name);

        Assert.Equal(
            "ux_brands_name_normalized",
            await ViolationAsync(
                "INSERT INTO catalog.brands (id, name, name_normalized, slug, status, created_at, updated_at) VALUES (gen_random_uuid(), $1, $2, $3, 'ACTIVE', now(), now())",
                name,
                name.ToLowerInvariant(),
                CatalogApi.Unique("slug")));
        Assert.Equal("ck_brands_status", await ViolationAsync("UPDATE catalog.brands SET status = 'DELETED' WHERE name = $1", name));
    }
}

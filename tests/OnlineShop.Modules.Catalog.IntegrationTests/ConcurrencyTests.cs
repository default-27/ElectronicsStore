using System.Text.Json;
using OnlineShop.Modules.Catalog.Application.Brands;
using OnlineShop.Modules.Catalog.Application.Categories;
using OnlineShop.Modules.Catalog.Application.Common;
using OnlineShop.Modules.Catalog.Application.Media;
using OnlineShop.Modules.Catalog.Application.Products;
using OnlineShop.Modules.Catalog.IntegrationTests.Infrastructure;

namespace OnlineShop.Modules.Catalog.IntegrationTests;

// Competing operations run in separate DI scopes (separate DbContexts and connections), released together.
public sealed class ConcurrencyTests(CatalogTestApp app)
{
    private const int Rounds = 4;

    private static readonly CancellationToken None = CancellationToken.None;

    private static async Task<(T1, T2)> RaceAsync<T1, T2>(Func<Task<T1>> first, Func<Task<T2>> second)
    {
        using var start = new SemaphoreSlim(0, 2);
        var a = Task.Run(async () => { await start.WaitAsync(); return await first(); });
        var b = Task.Run(async () => { await start.WaitAsync(); return await second(); });
        start.Release(2);
        return (await a, await b);
    }

    private Task<Result<T>> Run<TService, T>(Func<TService, Task<Result<T>>> action)
        where TService : notnull => app.InScopeAsync(action);

    [Fact] // Publishing sees the variant state that wins the product row lock
    public async Task Publish_and_archiving_the_last_active_variant_serialize()
    {
        var admin = await app.AdminAsync();
        for (var round = 0; round < Rounds; round++)
        {
            var productId = (await CatalogApi.CreateProductAsync(admin)).GetProperty("productId").GetGuid();
            var variantId = await CatalogApi.CreateVariantAsync(admin, productId);

            var (publish, archive) = await RaceAsync(
                () => Run<ProductAdminService, AdminProductView>(s => s.PublishAsync(productId, None)),
                () => Run<VariantAdminService, VariantAdminView>(s => s.ArchiveAsync(productId, variantId, None)));

            Assert.True(archive.IsSuccess);
            Assert.True(publish.IsSuccess || publish.Error!.Code == "product_requires_active_variant");
            var status = await app.Database.ScalarAsync<string>("SELECT status FROM catalog.products WHERE id = $1", productId);
            Assert.Equal(publish.IsSuccess ? "PUBLISHED" : "DRAFT", status);
        }
    }

    [Fact] // FR-CAT-007: two moves that together would form a cycle — at most one succeeds
    public async Task Concurrent_category_moves_cannot_create_a_cycle()
    {
        var admin = await app.AdminAsync();
        for (var round = 0; round < Rounds; round++)
        {
            var a = await CatalogApi.CreateCategoryAsync(admin);
            var b = await CatalogApi.CreateCategoryAsync(admin);

            var (moveA, moveB) = await RaceAsync(
                () => Run<CategoryAdminService, CategoryView>(s => s.UpdateAsync(a, new CategoryInput(b, "A " + a, null, null, null), None)),
                () => Run<CategoryAdminService, CategoryView>(s => s.UpdateAsync(b, new CategoryInput(a, "B " + b, null, null, null), None)));

            Assert.True(moveA.IsSuccess ^ moveB.IsSuccess);
            Assert.Equal("category_cycle", (moveA.Error ?? moveB.Error)!.Code);
            Assert.Equal(
                1L,
                await app.Database.ScalarAsync<long>("SELECT count(*) FROM catalog.categories WHERE id = ANY($1) AND parent_category_id IS NULL", new[] { a, b }));
        }
    }

    [Fact] // Two primary replacements leave exactly one primary
    public async Task Concurrent_primary_uploads_leave_exactly_one_primary()
    {
        var admin = await app.AdminAsync();
        for (var round = 0; round < Rounds; round++)
        {
            var productId = (await CatalogApi.CreateProductAsync(admin)).GetProperty("productId").GetGuid();
            var first = $"photo-{Guid.NewGuid():N}";
            var second = $"photo-{Guid.NewGuid():N}";
            app.Storage.AddSource(first);
            app.Storage.AddSource(second);

            var (x, y) = await RaceAsync(
                () => Run<MediaAdminService, MediaAdminView>(s => s.AddAsync(productId, new MediaInput(first, null, null, 0, true), None)),
                () => Run<MediaAdminService, MediaAdminView>(s => s.AddAsync(productId, new MediaInput(second, null, null, 1, true), None)));

            Assert.True(x.IsSuccess, x.Error?.Code);
            Assert.True(y.IsSuccess, y.Error?.Code);
            Assert.Equal(
                1L,
                await app.Database.ScalarAsync<long>(
                    "SELECT count(*) FROM catalog.product_media WHERE product_id = $1 AND is_primary AND status = 'ACTIVE'", productId));
        }
    }

    [Fact] // FR-CAT-004: concurrent duplicate SKUs — one wins, the other gets a conflict
    public async Task Concurrent_duplicate_skus_produce_one_variant_and_one_conflict()
    {
        var admin = await app.AdminAsync();
        for (var round = 0; round < Rounds; round++)
        {
            var p1 = (await CatalogApi.CreateProductAsync(admin)).GetProperty("productId").GetGuid();
            var p2 = (await CatalogApi.CreateProductAsync(admin)).GetProperty("productId").GetGuid();
            var sku = CatalogApi.Unique("RACE").ToUpperInvariant();
            var input = new VariantInput(sku, null, null, 10m, null);

            var (x, y) = await RaceAsync(
                () => Run<VariantAdminService, VariantAdminView>(s => s.CreateAsync(p1, input, None)),
                () => Run<VariantAdminService, VariantAdminView>(s => s.CreateAsync(p2, input, None)));

            Assert.True(x.IsSuccess ^ y.IsSuccess);
            Assert.Equal("sku_taken", (x.Error ?? y.Error)!.Code);
            Assert.Equal(1L, await app.Database.ScalarAsync<long>("SELECT count(*) FROM catalog.product_variants WHERE sku = $1", sku));
        }
    }

    [Fact] // Brand archive and a product write using that brand serialize (FOR UPDATE vs FOR SHARE)
    public async Task Brand_archive_and_product_creation_serialize()
    {
        var admin = await app.AdminAsync();
        for (var round = 0; round < Rounds; round++)
        {
            var brandId = await CatalogApi.CreateBrandAsync(admin);
            var input = new ProductInput("GENERIC", brandId, CatalogApi.Unique("Race"), null, null, null, null, JsonDocument.Parse("{}").RootElement, null);

            var (archive, create) = await RaceAsync(
                () => Run<BrandAdminService, BrandView>(s => s.ArchiveAsync(brandId, None)),
                () => Run<ProductAdminService, AdminProductView>(s => s.CreateAsync(input, None)));

            Assert.True(archive.IsSuccess);
            Assert.True(create.IsSuccess || create.Error!.Code == "brand_not_active", create.Error?.Code);
            Assert.Equal(
                create.IsSuccess ? 1L : 0L,
                await app.Database.ScalarAsync<long>("SELECT count(*) FROM catalog.products WHERE brand_id = $1", brandId));
        }
    }
}

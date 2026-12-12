using System.Net;
using System.Text.Json;
using OnlineShop.Modules.Catalog.IntegrationTests.Infrastructure;

namespace OnlineShop.Modules.Catalog.IntegrationTests;

// Media metadata lifecycle: PENDING_UPLOAD -> ACTIVE -> DELETION_PENDING -> DELETED, with retries after storage failures.
public sealed class MediaLifecycleTests(CatalogTestApp app)
{
    private static string NewSource() => $"photo-{Guid.NewGuid():N}";

    private static async Task<JsonElement[]> ListMediaAsync(Browser admin, Guid productId)
    {
        using var response = await admin.GetAsync($"{CatalogApi.Admin}/products/{productId}/media");
        return (await CatalogApi.ReadAsync(response, HttpStatusCode.OK)).EnumerateArray().ToArray();
    }

    private async Task<int> PublicImageCountAsync(string slug)
    {
        using var anonymous = app.NewBrowser();
        using var response = await anonymous.GetAsync($"/api/catalog/products/{slug}");
        return (await CatalogApi.ReadAsync(response, HttpStatusCode.OK)).GetProperty("images").GetArrayLength();
    }

    [Fact]
    public async Task A_failed_upload_stays_pending_and_hidden_until_retried()
    {
        var admin = await app.AdminAsync();
        var (productId, _, slug) = await CatalogApi.CreatePublishedProductAsync(admin);
        var source = NewSource();
        app.Storage.AddSource(source);
        app.Storage.FailNextEnsures(1);

        using (var failed = await admin.PostAsync($"{CatalogApi.Admin}/products/{productId}/media", new { sourceReference = source, isPrimary = true }))
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
            Assert.Equal("media_storage_unavailable", await Browser.ProblemCodeAsync(failed));
        }

        var pending = Assert.Single(await ListMediaAsync(admin, productId));
        Assert.Equal("PENDING_UPLOAD", pending.GetProperty("status").GetString());
        Assert.Equal(0, await PublicImageCountAsync(slug));

        using var retry = await admin.PostAsync($"{CatalogApi.Admin}/products/{productId}/media/{pending.GetProperty("mediaId").GetGuid()}/retry");
        var active = await CatalogApi.ReadAsync(retry, HttpStatusCode.OK);
        Assert.Equal("ACTIVE", active.GetProperty("status").GetString());
        Assert.True(active.GetProperty("isPrimary").GetBoolean());
        Assert.Equal(1, await PublicImageCountAsync(slug));
    }

    [Fact]
    public async Task Deletion_survives_a_storage_failure_and_completes_on_retry()
    {
        var admin = await app.AdminAsync();
        var (productId, _, slug) = await CatalogApi.CreatePublishedProductAsync(admin);
        var source = NewSource();
        app.Storage.AddSource(source);
        Guid mediaId;
        using (var added = await admin.PostAsync($"{CatalogApi.Admin}/products/{productId}/media", new { sourceReference = source, isPrimary = true }))
        {
            mediaId = (await CatalogApi.ReadAsync(added, HttpStatusCode.Created)).GetProperty("mediaId").GetGuid();
        }

        app.Storage.FailNextDeletes(1);
        using (var failed = await admin.DeleteAsync($"{CatalogApi.Admin}/products/{productId}/media/{mediaId}"))
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        }

        Assert.Equal("DELETION_PENDING", await app.Database.ScalarAsync<string>("SELECT status FROM catalog.product_media WHERE id = $1", mediaId));
        Assert.Equal(0, await PublicImageCountAsync(slug));

        using var retry = await admin.PostAsync($"{CatalogApi.Admin}/products/{productId}/media/{mediaId}/retry");
        Assert.Equal("DELETED", (await CatalogApi.ReadAsync(retry, HttpStatusCode.OK)).GetProperty("status").GetString());
        Assert.False(await app.Database.ScalarAsync<bool>("SELECT is_primary FROM catalog.product_media WHERE id = $1", mediaId));
    }

    [Theory]
    [InlineData("image/gif", 1000L, "media_type_not_allowed")]
    [InlineData("image/jpeg", 5_000_000L, "media_too_large")]
    public async Task Disallowed_formats_and_oversized_images_are_rejected_before_anything_is_stored(string mime, long size, string code)
    {
        var admin = await app.AdminAsync();
        var productId = (await CatalogApi.CreateProductAsync(admin)).GetProperty("productId").GetGuid();
        var source = NewSource();
        app.Storage.AddSource(source, mime, size);

        using var response = await admin.PostAsync($"{CatalogApi.Admin}/products/{productId}/media", new { sourceReference = source });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(code, await Browser.ProblemCodeAsync(response));
        Assert.Empty(await ListMediaAsync(admin, productId));
    }

    [Fact]
    public async Task Setting_a_new_primary_demotes_the_previous_one()
    {
        var admin = await app.AdminAsync();
        var productId = (await CatalogApi.CreateProductAsync(admin)).GetProperty("productId").GetGuid();
        var ids = new List<Guid>();
        for (var i = 0; i < 2; i++)
        {
            var source = NewSource();
            app.Storage.AddSource(source);
            using var added = await admin.PostAsync($"{CatalogApi.Admin}/products/{productId}/media", new { sourceReference = source, isPrimary = true });
            ids.Add((await CatalogApi.ReadAsync(added, HttpStatusCode.Created)).GetProperty("mediaId").GetGuid());
        }

        using (var promote = await admin.PostAsync($"{CatalogApi.Admin}/products/{productId}/media/{ids[0]}/primary"))
        {
            await CatalogApi.ReadAsync(promote, HttpStatusCode.OK);
        }

        var media = await ListMediaAsync(admin, productId);
        Assert.Equal([ids[0]], media.Where(m => m.GetProperty("isPrimary").GetBoolean()).Select(m => m.GetProperty("mediaId").GetGuid()));
    }

    [Fact]
    public async Task Variant_images_must_belong_to_the_same_product()
    {
        var admin = await app.AdminAsync();
        var productA = (await CatalogApi.CreateProductAsync(admin)).GetProperty("productId").GetGuid();
        var productB = (await CatalogApi.CreateProductAsync(admin)).GetProperty("productId").GetGuid();
        var variantOfB = await CatalogApi.CreateVariantAsync(admin, productB, activate: false);
        var source = NewSource();
        app.Storage.AddSource(source);

        using var response = await admin.PostAsync($"{CatalogApi.Admin}/products/{productA}/media", new { sourceReference = source, variantId = variantOfB });

        Assert.Equal("media_variant_invalid", await Browser.ProblemCodeAsync(response));
    }
}

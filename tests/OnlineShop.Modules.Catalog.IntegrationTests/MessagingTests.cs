using System.Net;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using OnlineShop.Modules.Catalog.Contracts;
using OnlineShop.Modules.Catalog.IntegrationTests.Infrastructure;

namespace OnlineShop.Modules.Catalog.IntegrationTests;

// Catalog's public contracts: events through the EF Core Bus Outbox, and the purchase-snapshot request/response.
public sealed class MessagingTests(CatalogTestApp app)
{
    [Fact] // Variant creation and its event commit together (the event reaches subscribers after commit)
    public async Task Creating_a_variant_publishes_ProductVariantCreated()
    {
        var admin = await app.AdminAsync();
        var productId = (await CatalogApi.CreateProductAsync(admin)).GetProperty("productId").GetGuid();

        var variantId = await CatalogApi.CreateVariantAsync(admin, productId, activate: false);

        var created = await app.Events.WaitForAsync<ProductVariantCreated>(e => e.VariantId == variantId);
        Assert.Equal(productId, created.ProductId);
    }

    [Fact] // A rolled-back change publishes nothing
    public async Task A_rejected_variant_publishes_no_event()
    {
        var admin = await app.AdminAsync();
        var productId = (await CatalogApi.CreateProductAsync(admin)).GetProperty("productId").GetGuid();
        var sku = CatalogApi.Unique("ONCE").ToUpperInvariant();
        await CatalogApi.CreateVariantAsync(admin, productId, sku: sku, activate: false);

        using (var duplicate = await admin.PostAsync($"{CatalogApi.Admin}/products/{productId}/variants", new { sku, price = 5m, optionValues = new { color = "Red" } }))
        {
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        }

        // A later event from the same product proves the outbox has moved past the rejected request.
        var marker = await CatalogApi.CreateVariantAsync(admin, productId, optionValues: new { color = "Blue" }, activate: false);
        await app.Events.WaitForAsync<ProductVariantCreated>(e => e.VariantId == marker);
        Assert.Single(app.Events.OfType<ProductVariantCreated>(), e => e.Sku == sku);
    }

    [Fact] // Purchasable = product PUBLISHED and variant ACTIVE; every change is announced
    public async Task Publishing_and_archiving_announce_purchasability_changes()
    {
        var admin = await app.AdminAsync();
        var (productId, variantId, _) = await CatalogApi.CreatePublishedProductAsync(admin);

        var purchasable = await app.Events.WaitForAsync<ProductVariantPurchasabilityChanged>(e => e.VariantId == variantId && e.IsPurchasable);
        Assert.Equal("PUBLISHED", purchasable.ProductStatus);
        Assert.Equal("ACTIVE", purchasable.VariantStatus);

        using (var archive = await admin.PostAsync($"{CatalogApi.Admin}/products/{productId}/variants/{variantId}/archive"))
        {
            await CatalogApi.ReadAsync(archive, HttpStatusCode.OK);
        }

        var withdrawn = await app.Events.WaitForAsync<ProductVariantPurchasabilityChanged>(e => e.VariantId == variantId && !e.IsPurchasable);
        Assert.Equal("ARCHIVED", withdrawn.VariantStatus);
    }

    [Fact] // Checkout's ordering point: snapshots carry purchasability, category ancestors and missing IDs
    public async Task Purchase_snapshot_requests_are_answered_from_the_current_catalog()
    {
        var admin = await app.AdminAsync();
        var parent = await CatalogApi.CreateCategoryAsync(admin);
        var child = await CatalogApi.CreateCategoryAsync(admin, parent);
        var (_, published, _) = await CatalogApi.CreatePublishedProductAsync(admin, categoryIds: [child], price: 249.5m);
        var draftProduct = (await CatalogApi.CreateProductAsync(admin)).GetProperty("productId").GetGuid();
        var draft = await CatalogApi.CreateVariantAsync(admin, draftProduct);
        var missing = Guid.NewGuid();

        await using var scope = app.Factory.Services.CreateAsyncScope();
        var client = scope.ServiceProvider.GetRequiredService<IRequestClient<GetVariantPurchaseSnapshots>>();
        var response = await client.GetResponse<VariantPurchaseSnapshots>(
            new GetVariantPurchaseSnapshots([published, draft, missing]), TestContext.Current.CancellationToken);

        var snapshots = response.Message;
        Assert.Equal([missing], snapshots.MissingVariantIds);
        var item = snapshots.Items.Single(i => i.VariantId == published);
        Assert.True(item.IsPurchasable);
        Assert.Equal(249.5m, item.UnitPrice);
        Assert.Equal("USD", item.Currency);
        Assert.Equal(new[] { parent, child }.Order(), item.CategoryIds.Order());
        Assert.False(snapshots.Items.Single(i => i.VariantId == draft).IsPurchasable);
    }
}

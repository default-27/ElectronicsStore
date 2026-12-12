using OnlineShop.Modules.Catalog.Domain.Brands;
using OnlineShop.Modules.Catalog.Domain.Categories;
using OnlineShop.Modules.Catalog.Domain.Common;
using OnlineShop.Modules.Catalog.Domain.Media;
using OnlineShop.Modules.Catalog.Domain.Products;
using OnlineShop.Modules.Catalog.Domain.ProductTypes;

namespace OnlineShop.Modules.Catalog.UnitTests;

public sealed class CatalogDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private static Product NewProduct() => Product.CreateDraft(
        Guid.CreateVersion7(),
        ProductTypeRegistry.Generic,
        null,
        ProductDetails.Create("Pulse 2 Smartwatch", null, null, null, null),
        "{}",
        Now);

    private static ProductVariant NewVariant(Guid productId, string sku = " vx-001 ", decimal price = 10m) =>
        ProductVariant.Create(Guid.CreateVersion7(), productId, sku, null, "{}", price, null, Now);

    [Fact] // FR-ADMIN-PROD-001
    public void New_products_are_drafts_with_a_slug_derived_from_the_name()
    {
        var product = NewProduct();

        Assert.Equal(ProductStatus.Draft, product.Status);
        Assert.Equal("pulse-2-smartwatch", product.Slug);
        Assert.Null(product.PublishedAt);
    }

    [Fact] // FR-ADMIN-PROD-004: a product needs an ACTIVE variant before publishing
    public void Publishing_requires_an_active_variant()
    {
        var product = NewProduct();

        var error = Assert.Throws<DomainException>(() => product.Publish(hasActiveVariant: false, Now));

        Assert.Equal("product_requires_active_variant", error.Code);
        Assert.Equal(DomainErrorKind.Conflict, error.Kind);
        Assert.Equal(ProductStatus.Draft, product.Status);
    }

    [Fact] // FR-ADMIN-PROD-004, FR-ADMIN-PROD-005, FR-CAT-016
    public void Products_publish_archive_and_can_be_published_again()
    {
        var product = NewProduct();
        product.Publish(true, Now);
        Assert.Equal(ProductStatus.Published, product.Status);
        Assert.Equal(Now, product.PublishedAt);

        product.Archive(Now.AddDays(1));
        Assert.Equal(ProductStatus.Archived, product.Status);
        Assert.False(product.IsPublished);

        product.Publish(true, Now.AddDays(2));
        Assert.Equal(ProductStatus.Published, product.Status);
    }

    [Fact]
    public void Explicit_slugs_must_already_be_url_safe()
    {
        Assert.Equal("slug_invalid", Assert.Throws<DomainException>(() => ProductDetails.Create("Name", "Not A Slug", null, null, null)).Code);
        Assert.Equal("my-slug-2", ProductDetails.Create("Name", "my-slug-2", null, null, null).Slug);
    }

    [Fact] // FR-CAT-004: SKU is upper-case/trimmed
    public void Skus_are_normalized_to_upper_case()
    {
        Assert.Equal("VX-001", NewVariant(Guid.NewGuid()).Sku);
        Assert.Equal("sku_invalid", Assert.Throws<DomainException>(() => ProductVariant.NormalizeSku("AB 12")).Code);
        Assert.Equal("sku_required", Assert.Throws<DomainException>(() => ProductVariant.NormalizeSku("  ")).Code);
    }

    [Fact] // FR-CAT-003: a product without options gets a "Standard" default variant with {}
    public void Default_variants_are_named_standard_with_empty_options()
    {
        var variant = NewVariant(Guid.NewGuid());

        Assert.Equal("Standard", variant.DisplayName);
        Assert.Equal("{}", variant.OptionValues);
        Assert.Equal(ProductVariant.DefaultMaxPerCheckoutQuantity, variant.MaxPerCheckoutQuantity);
        Assert.Equal(VariantStatus.Draft, variant.Status);
    }

    [Theory] // FR-CAT-005: price > 0 USD with two decimals
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("10.001")]
    public void Invalid_prices_are_rejected(string price)
    {
        var parsed = decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Throws<DomainException>(() => NewVariant(Guid.NewGuid(), price: parsed));
    }

    [Fact]
    public void Max_per_checkout_quantity_must_be_positive()
    {
        var variant = NewVariant(Guid.NewGuid());

        Assert.Equal(
            "max_per_checkout_quantity_invalid",
            Assert.Throws<DomainException>(() => variant.Update(null, 10m, 0, Now)).Code);
    }

    [Fact] // Archived SKUs/combinations stay reserved: identity is fixed after DRAFT
    public void Sku_and_options_can_change_only_while_draft()
    {
        var variant = NewVariant(Guid.NewGuid());
        variant.ChangeIdentity("VX-002", """{"color":"Red"}""", Now);
        Assert.Equal("VX-002", variant.Sku);

        variant.Activate(Now);
        var error = Assert.Throws<DomainException>(() => variant.ChangeIdentity("VX-003", "{}", Now));
        Assert.Equal("variant_identity_locked", error.Code);

        variant.ChangeIdentity("vx-002", """{"color":"Red"}""", Now); // unchanged identity is allowed
    }

    [Fact] // FR-CAT-017: archived variants can be reactivated; lifecycle is soft
    public void Variants_move_between_active_and_archived()
    {
        var variant = NewVariant(Guid.NewGuid());
        variant.Activate(Now);
        Assert.True(variant.IsActive);
        variant.Archive(Now);
        Assert.Equal(VariantStatus.Archived, variant.Status);
        variant.Activate(Now);
        Assert.True(variant.IsActive);
    }

    [Fact]
    public void Brand_names_are_normalized_for_uniqueness()
    {
        var brand = Brand.Create(Guid.NewGuid(), "  Kestrel Audio ", null, Now);

        Assert.Equal("Kestrel Audio", brand.Name);
        Assert.Equal("kestrel audio", brand.NameNormalized);
        Assert.Equal("kestrel-audio", brand.Slug);

        brand.Archive(Now);
        Assert.False(brand.IsActive);
        Assert.Equal(Now, brand.ArchivedAt);
        brand.Restore(Now);
        Assert.True(brand.IsActive);
        Assert.Null(brand.ArchivedAt);
    }

    [Fact] // FR-CAT-007
    public void Categories_cannot_be_their_own_parent()
    {
        var category = Category.Create(Guid.NewGuid(), null, "Audio", null, null, 0, Now);

        Assert.Equal("category_cycle", Assert.Throws<DomainException>(() => category.MoveTo(category.Id, Now)).Code);
        Assert.Equal("display_order_invalid", Assert.Throws<DomainException>(() => category.Update("Audio", null, null, -1, Now)).Code);
    }

    [Fact]
    public void Media_activates_only_from_pending_and_deletion_keeps_the_key_until_completed()
    {
        var media = ProductMedia.CreatePending(Guid.NewGuid(), Guid.NewGuid(), null, "key/1", "image/jpeg", 100, null, 0, requestPrimary: true, Now);
        Assert.Equal(MediaStatus.PendingUpload, media.Status);
        Assert.True(media.IsPrimary);

        media.Activate(Now);
        Assert.True(media.IsActive);

        Assert.Equal("media_not_deleting", Assert.Throws<DomainException>(() => media.MarkDeleted(Now)).Code);
        media.MarkDeletionPending(Now);
        Assert.False(media.IsPrimary);
        Assert.Equal("key/1", media.StorageKey);
        Assert.Equal("media_not_pending", Assert.Throws<DomainException>(() => media.Activate(Now)).Code);

        media.MarkDeleted(Now);
        Assert.Equal(MediaStatus.Deleted, media.Status);
        Assert.Equal(Now, media.DeletedAt);
    }

    [Fact]
    public void Media_needs_a_positive_size()
    {
        Assert.Throws<DomainException>(() =>
            ProductMedia.CreatePending(Guid.NewGuid(), Guid.NewGuid(), null, "k", "image/jpeg", 0, null, 0, false, Now));
    }
}

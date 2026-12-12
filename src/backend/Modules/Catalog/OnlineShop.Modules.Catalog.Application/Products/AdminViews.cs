using System.Text.Json;
using OnlineShop.Modules.Catalog.Application.Abstractions;
using OnlineShop.Modules.Catalog.Application.Common;
using OnlineShop.Modules.Catalog.Domain.Media;
using OnlineShop.Modules.Catalog.Domain.Products;

namespace OnlineShop.Modules.Catalog.Application.Products;

public sealed record VariantAdminView(
    Guid VariantId,
    string Sku,
    string DisplayName,
    JsonElement OptionValues,
    decimal Price,
    string Currency,
    int MaxPerCheckoutQuantity,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static VariantAdminView From(ProductVariant variant)
    {
        ArgumentNullException.ThrowIfNull(variant);
        return new VariantAdminView(
            variant.Id,
            variant.Sku,
            variant.DisplayName,
            JsonText.Parse(variant.OptionValues),
            variant.Price,
            Common.Currency.Usd,
            variant.MaxPerCheckoutQuantity,
            VariantStatusCodes.ToCode(variant.Status),
            variant.CreatedAt,
            variant.UpdatedAt);
    }
}

public sealed record MediaAdminView(
    Guid MediaId,
    Guid? VariantId,
    string Url,
    string MimeType,
    long FileSizeBytes,
    string? AltText,
    int DisplayOrder,
    bool IsPrimary,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static MediaAdminView From(ProductMedia media, IProductMediaStorage storage)
    {
        ArgumentNullException.ThrowIfNull(media);
        ArgumentNullException.ThrowIfNull(storage);
        return new MediaAdminView(
            media.Id,
            media.VariantId,
            storage.GetPublicUrl(media.StorageKey),
            media.MimeType,
            media.FileSizeBytes,
            media.AltText,
            media.DisplayOrder,
            media.IsPrimary,
            MediaStatusCodes.ToCode(media.Status),
            media.CreatedAt,
            media.UpdatedAt);
    }
}

public sealed record AdminProductView(
    Guid ProductId,
    string ProductTypeCode,
    Guid? BrandId,
    string? BrandName,
    string Name,
    string Slug,
    string? Description,
    string? ModelName,
    string? ModelNumber,
    JsonElement Specifications,
    string Status,
    DateTimeOffset? PublishedAt,
    IReadOnlyList<Guid> CategoryIds,
    IReadOnlyList<VariantAdminView> Variants,
    IReadOnlyList<MediaAdminView> Media,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static AdminProductView From(ProductAggregate aggregate, IProductMediaStorage storage)
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        var product = aggregate.Product;
        return new AdminProductView(
            product.Id,
            product.ProductTypeCode,
            product.BrandId,
            aggregate.Brand?.Name,
            product.Name,
            product.Slug,
            product.Description,
            product.ModelName,
            product.ModelNumber,
            JsonText.Parse(product.Specifications),
            ProductStatusCodes.ToCode(product.Status),
            product.PublishedAt,
            aggregate.CategoryIds,
            aggregate.Variants.OrderBy(v => v.CreatedAt).Select(VariantAdminView.From).ToList(),
            aggregate.Media
                .OrderBy(m => m.VariantId.HasValue)
                .ThenBy(m => m.DisplayOrder)
                .ThenBy(m => m.CreatedAt)
                .Select(m => MediaAdminView.From(m, storage))
                .ToList(),
            product.CreatedAt,
            product.UpdatedAt);
    }
}

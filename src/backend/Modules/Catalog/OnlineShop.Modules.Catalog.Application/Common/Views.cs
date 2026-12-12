using System.Text.Json;
using OnlineShop.Modules.Catalog.Domain.Brands;
using OnlineShop.Modules.Catalog.Domain.ProductTypes;

namespace OnlineShop.Modules.Catalog.Application.Common;

public sealed record BrandRef(Guid BrandId, string Name, string Slug);

public sealed record CategoryRef(Guid CategoryId, string Name, string Slug);

public sealed record BrandView(
    Guid BrandId,
    string Name,
    string Slug,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? ArchivedAt)
{
    public static BrandView From(Brand brand)
    {
        ArgumentNullException.ThrowIfNull(brand);
        return new BrandView(
            brand.Id, brand.Name, brand.Slug, BrandStatusCodes.ToCode(brand.Status), brand.CreatedAt, brand.UpdatedAt, brand.ArchivedAt);
    }
}

public sealed record ImageView(Guid MediaId, Guid? VariantId, string Url, string? AltText, bool IsPrimary, int DisplayOrder);

public sealed record AttributeView(
    string Key,
    string Label,
    string Kind,
    bool Required,
    string? Unit,
    decimal? Min,
    decimal? Max,
    IReadOnlyList<string>? AllowedValues,
    bool Filterable)
{
    public static AttributeView From(AttributeDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var kind = definition.Kind switch
        {
            AttributeKind.WholeNumber => "integer",
            AttributeKind.Number => "number",
            AttributeKind.Text => "text",
            AttributeKind.YesNo => "boolean",
            AttributeKind.Choice => "choice",
            _ => throw new ArgumentOutOfRangeException(nameof(definition)),
        };
        return new AttributeView(
            definition.Key,
            definition.Label,
            kind,
            definition.Required,
            definition.Unit,
            definition.Min,
            definition.Max,
            definition.AllowedValues,
            definition.Filterable);
    }
}

public sealed record ProductTypeView(string Code, string DisplayName, IReadOnlyList<AttributeView> Specifications, IReadOnlyList<AttributeView> Options)
{
    public static ProductTypeView From(ProductTypeDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return new ProductTypeView(
            definition.Code,
            definition.DisplayName,
            definition.Specifications.Select(AttributeView.From).ToList(),
            definition.Options.Select(AttributeView.From).ToList());
    }
}

/// <summary>Variant availability as shown to customers. <c>UNKNOWN</c> until Inventory (Phase 03) supplies it.</summary>
public sealed record AvailabilityView(string Status, int? AvailableQuantity);

public sealed record VariantView(
    Guid VariantId,
    string Sku,
    string DisplayName,
    JsonElement OptionValues,
    decimal Price,
    string Currency,
    int MaxPerCheckoutQuantity,
    string Status,
    bool IsPurchasable,
    AvailabilityView Availability,
    IReadOnlyList<ImageView> Images);

public static class Currency
{
    /// <summary>V1 store currency (ISO 4217); all Catalog prices are USD.</summary>
    public const string Usd = "USD";
}

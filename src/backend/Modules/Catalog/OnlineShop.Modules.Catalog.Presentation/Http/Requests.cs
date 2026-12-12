using System.Text.Json;

namespace OnlineShop.Modules.Catalog.Presentation.Http;

public sealed record BrandRequest(string? Name, string? Slug);

public sealed record CategoryRequest(Guid? ParentCategoryId, string? Name, string? Slug, string? Description, int? DisplayOrder);

public sealed record CategoryStatusRequest(string? Status);

/// <param name="Specifications">JSON object validated against the product type's specification keys.</param>
public sealed record ProductRequest(
    string? ProductTypeCode,
    Guid? BrandId,
    string? Name,
    string? Slug,
    string? Description,
    string? ModelName,
    string? ModelNumber,
    JsonElement? Specifications,
    IReadOnlyList<Guid>? CategoryIds);

/// <param name="OptionValues">JSON object of option values; omit or <c>{}</c> for a default variant.</param>
public sealed record VariantRequest(string? Sku, string? DisplayName, JsonElement? OptionValues, decimal? Price, short? MaxPerCheckoutQuantity);

/// <param name="SourceReference">Unsplash photo ID or images.unsplash.com photo URL.</param>
public sealed record MediaRequest(string? SourceReference, Guid? VariantId, string? AltText, int? DisplayOrder, bool? IsPrimary);

public sealed record MediaDetailsRequest(string? AltText, int? DisplayOrder);

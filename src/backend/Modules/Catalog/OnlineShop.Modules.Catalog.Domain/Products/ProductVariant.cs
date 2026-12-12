using OnlineShop.Modules.Catalog.Domain.Common;

namespace OnlineShop.Modules.Catalog.Domain.Products;

/// <summary>
/// One exact purchasable configuration of a product: owns the SKU, option values and current USD price.
/// Lifecycle: DRAFT → ACTIVE ⇄ ARCHIVED, DRAFT → ARCHIVED. SKU and options are fixed once the variant
/// leaves DRAFT because other modules snapshot them; archived SKUs/combinations stay reserved.
/// </summary>
public sealed class ProductVariant
{
    public const int SkuMaxLength = 80;
    public const int DisplayNameMaxLength = 160;
    public const short DefaultMaxPerCheckoutQuantity = 5;
    public const string DefaultDisplayName = "Standard";

    /// <summary>numeric(18,2): 16 integer digits.</summary>
    public const decimal MaxPrice = 9_999_999_999_999_999.99m;

    private ProductVariant()
    {
        Sku = string.Empty;
        DisplayName = string.Empty;
        OptionValues = "{}";
    }

    public Guid Id { get; private set; }

    public Guid ProductId { get; private set; }

    /// <summary>Upper-case, trimmed, unique in the store.</summary>
    public string Sku { get; private set; }

    public string DisplayName { get; private set; }

    /// <summary>Canonical JSON object of SKU-specific options; the default variant uses <c>{}</c>.</summary>
    public string OptionValues { get; private set; }

    /// <summary>Current USD price, greater than zero, two decimals.</summary>
    public decimal Price { get; private set; }

    public short MaxPerCheckoutQuantity { get; private set; }

    public VariantStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public bool IsActive => Status == VariantStatus.Active;

    public static ProductVariant Create(
        Guid id,
        Guid productId,
        string? sku,
        string? displayName,
        string canonicalOptionValues,
        decimal price,
        short? maxPerCheckoutQuantity,
        DateTimeOffset now)
    {
        var variant = new ProductVariant
        {
            Id = id,
            ProductId = productId,
            Status = VariantStatus.Draft,
            CreatedAt = now,
        };
        variant.SetIdentity(sku, canonicalOptionValues);
        variant.Update(displayName, price, maxPerCheckoutQuantity ?? DefaultMaxPerCheckoutQuantity, now);
        return variant;
    }

    public void Update(string? displayName, decimal price, short maxPerCheckoutQuantity, DateTimeOffset now)
    {
        DisplayName = string.IsNullOrWhiteSpace(displayName)
            ? DefaultDisplayName
            : Text.Required(displayName, DisplayNameMaxLength, "displayName", "Variant name");
        Price = ValidPrice(price);
        if (maxPerCheckoutQuantity <= 0)
        {
            throw new DomainException(
                "max_per_checkout_quantity_invalid",
                "Maximum quantity per checkout must be greater than zero.",
                field: "maxPerCheckoutQuantity");
        }

        MaxPerCheckoutQuantity = maxPerCheckoutQuantity;
        UpdatedAt = now;
    }

    /// <summary>Changes SKU and options; only while DRAFT, before any other module can have referenced them.</summary>
    public void ChangeIdentity(string? sku, string canonicalOptionValues, DateTimeOffset now)
    {
        var normalizedSku = NormalizeSku(sku);
        if (normalizedSku == Sku && canonicalOptionValues == OptionValues)
        {
            return;
        }

        if (Status != VariantStatus.Draft)
        {
            throw new DomainException(
                "variant_identity_locked",
                "SKU and options can only change while the variant is a draft.",
                DomainErrorKind.Conflict,
                "sku");
        }

        SetIdentity(sku, canonicalOptionValues);
        UpdatedAt = now;
    }

    public void Activate(DateTimeOffset now)
    {
        if (Status == VariantStatus.Active)
        {
            return;
        }

        Status = VariantStatus.Active;
        UpdatedAt = now;
    }

    public void Archive(DateTimeOffset now)
    {
        if (Status == VariantStatus.Archived)
        {
            return;
        }

        Status = VariantStatus.Archived;
        UpdatedAt = now;
    }

    public static string NormalizeSku(string? sku)
    {
        var trimmed = sku?.Trim().ToUpperInvariant() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new DomainException("sku_required", "SKU is required.", field: "sku");
        }

        if (trimmed.Length > SkuMaxLength)
        {
            throw new DomainException("sku_too_long", $"SKU must be at most {SkuMaxLength} characters.", field: "sku");
        }

        if (trimmed.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
        {
            throw new DomainException("sku_invalid", "SKU cannot contain spaces.", field: "sku");
        }

        return trimmed;
    }

    public static decimal ValidPrice(decimal price)
    {
        if (price <= 0)
        {
            throw new DomainException("price_invalid", "Price must be greater than zero.", field: "price");
        }

        if (decimal.Round(price, 2) != price)
        {
            throw new DomainException("price_precision_invalid", "Price can have at most two decimal places.", field: "price");
        }

        if (price > MaxPrice)
        {
            throw new DomainException("price_too_large", "Price is too large.", field: "price");
        }

        return price;
    }

    private void SetIdentity(string? sku, string canonicalOptionValues)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(canonicalOptionValues);
        Sku = NormalizeSku(sku);
        OptionValues = canonicalOptionValues;
    }
}

namespace OnlineShop.Modules.Catalog.Domain.Products;

public enum ProductStatus
{
    Draft = 1,
    Published = 2,

    /// <summary>Soft deactivation: blocks future purchases, keeps history.</summary>
    Archived = 3,
}

public static class ProductStatusCodes
{
    public const string Draft = "DRAFT";
    public const string Published = "PUBLISHED";
    public const string Archived = "ARCHIVED";

    public static string ToCode(ProductStatus status) => status switch
    {
        ProductStatus.Draft => Draft,
        ProductStatus.Published => Published,
        ProductStatus.Archived => Archived,
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };

    public static ProductStatus FromCode(string code) => code switch
    {
        Draft => ProductStatus.Draft,
        Published => ProductStatus.Published,
        Archived => ProductStatus.Archived,
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Unknown product status."),
    };

    public static bool TryFromCode(string? code, out ProductStatus status)
    {
        switch (code?.Trim().ToUpperInvariant())
        {
            case Draft: status = ProductStatus.Draft; return true;
            case Published: status = ProductStatus.Published; return true;
            case Archived: status = ProductStatus.Archived; return true;
            default: status = default; return false;
        }
    }
}

public enum VariantStatus
{
    Draft = 1,
    Active = 2,

    /// <summary>Soft deactivation; the SKU and option combination stay reserved.</summary>
    Archived = 3,
}

public static class VariantStatusCodes
{
    public const string Draft = "DRAFT";
    public const string Active = "ACTIVE";
    public const string Archived = "ARCHIVED";

    public static string ToCode(VariantStatus status) => status switch
    {
        VariantStatus.Draft => Draft,
        VariantStatus.Active => Active,
        VariantStatus.Archived => Archived,
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };

    public static VariantStatus FromCode(string code) => code switch
    {
        Draft => VariantStatus.Draft,
        Active => VariantStatus.Active,
        Archived => VariantStatus.Archived,
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Unknown variant status."),
    };
}

using OnlineShop.Modules.Catalog.Domain.Common;

namespace OnlineShop.Modules.Catalog.Application.Common;

public static class CatalogErrors
{
    public static readonly UseCaseError BrandNotFound = new("brand_not_found", "Brand not found.", ErrorKind.NotFound);

    public static readonly UseCaseError BrandNotActive =
        new("brand_not_active", "Only an active brand can be assigned to a product.", ErrorKind.Conflict, "brandId");

    public static readonly UseCaseError CategoryNotFound = new("category_not_found", "Category not found.", ErrorKind.NotFound);

    public static readonly UseCaseError ParentCategoryNotFound =
        new("parent_category_not_found", "Parent category not found.", ErrorKind.Validation, "parentCategoryId");

    public static readonly UseCaseError CategoryCycle =
        new("category_cycle", "A category cannot be moved under itself or one of its descendants.", ErrorKind.Conflict, "parentCategoryId");

    public static readonly UseCaseError CategoryUnknown =
        new("category_unknown", "One or more categories do not exist.", ErrorKind.Validation, "categoryIds");

    public static readonly UseCaseError CategoryArchived =
        new("category_archived", "Products cannot be added to an archived category.", ErrorKind.Conflict, "categoryIds");

    public static readonly UseCaseError CategoryStatusInvalid =
        new("category_status_invalid", "Status must be ACTIVE, HIDDEN or ARCHIVED.", ErrorKind.Validation, "status");

    public static readonly UseCaseError ProductNotFound = new("product_not_found", "Product not found.", ErrorKind.NotFound);

    public static readonly UseCaseError VariantNotFound = new("variant_not_found", "Variant not found.", ErrorKind.NotFound);

    public static readonly UseCaseError MediaVariantInvalid =
        new("media_variant_invalid", "The variant does not belong to this product.", ErrorKind.Validation, "variantId");

    public static readonly UseCaseError MediaNotFound = new("media_not_found", "Image not found.", ErrorKind.NotFound);

    public static readonly UseCaseError MediaNotActive =
        new("media_not_active", "Only an active image can be made primary.", ErrorKind.Conflict);

    public static readonly UseCaseError MediaTypeNotAllowed =
        new("media_type_not_allowed", "This image format is not allowed.", ErrorKind.Validation, "sourceReference");

    public static readonly UseCaseError MediaTooLarge =
        new("media_too_large", "The image is larger than the allowed maximum.", ErrorKind.Validation, "sourceReference");

    public static readonly UseCaseError MediaSourceInvalid =
        new("media_source_invalid", "The image reference is not valid.", ErrorKind.Validation, "sourceReference");

    public static readonly UseCaseError MediaSourceNotFound =
        new("media_source_not_found", "The image could not be found at the storage provider.", ErrorKind.Validation, "sourceReference");

    public static readonly UseCaseError MediaStorageUnavailable =
        new("media_storage_unavailable", "Image storage could not be reached. Try again.", ErrorKind.Unavailable);

    public static readonly UseCaseError FilterInvalid =
        new("filter_invalid", "Attribute filters need a product type.", ErrorKind.Validation, "type");

    public static readonly UseCaseError PriceRangeInvalid =
        new("price_range_invalid", "Minimum price cannot be greater than maximum price.", ErrorKind.Validation, "minPrice");

    public static readonly UseCaseError SortInvalid =
        new("sort_invalid", "Sort must be relevance, newest, price_asc, price_desc or name.", ErrorKind.Validation, "sort");

    public static readonly UseCaseError TooManyVariants =
        new("too_many_variants", "Too many variant IDs in one request.", ErrorKind.Validation, "variantIds");

    public static readonly UseCaseError BrandNameTaken = new("brand_name_taken", "A brand with this name already exists.", ErrorKind.Conflict, "name");

    public static readonly UseCaseError SlugTaken = new("slug_taken", "This slug is already in use.", ErrorKind.Conflict, "slug");

    public static readonly UseCaseError SkuTaken =
        new("sku_taken", "This SKU is already in use (archived SKUs stay reserved).", ErrorKind.Conflict, "sku");

    public static readonly UseCaseError OptionCombinationTaken =
        new("option_combination_taken", "Another variant of this product already has these options.", ErrorKind.Conflict, "optionValues");

    public static readonly UseCaseError ConcurrentChange =
        new("concurrent_change", "The request conflicts with another change. Try again.", ErrorKind.Conflict);

    public static UseCaseError FromDomain(DomainException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        var kind = exception.Kind == DomainErrorKind.Conflict ? ErrorKind.Conflict : ErrorKind.Validation;
        return new UseCaseError(exception.Code, exception.Message, kind, exception.Field);
    }

    /// <summary>Maps a unique index violation to the error for the value it protects.</summary>
    public static UseCaseError FromUniqueViolation(UniqueConstraintViolationException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return exception.ConstraintName switch
        {
            CatalogConstraints.BrandsNameNormalized => BrandNameTaken,
            CatalogConstraints.BrandsSlug or CatalogConstraints.ProductsSlug or CatalogConstraints.CategoriesSlug => SlugTaken,
            CatalogConstraints.VariantsSku => SkuTaken,
            CatalogConstraints.VariantsProductOptions => OptionCombinationTaken,
            _ => ConcurrentChange,
        };
    }
}

/// <summary>Database constraint names the Application relies on.</summary>
public static class CatalogConstraints
{
    public const string BrandsNameNormalized = "ux_brands_name_normalized";
    public const string BrandsSlug = "ux_brands_slug";
    public const string ProductsSlug = "ux_products_slug";
    public const string CategoriesSlug = "ux_categories_slug";
    public const string VariantsSku = "ux_product_variants_sku";
    public const string VariantsProductOptions = "ux_product_variants_product_id_option_values";
    public const string MediaStorageKey = "ux_product_media_storage_key";
    public const string MediaProductPrimary = "ux_product_media_product_primary";
    public const string MediaVariantPrimary = "ux_product_media_variant_primary";
}

/// <summary>Raised by persistence when a unique constraint rejects a write.</summary>
public sealed class UniqueConstraintViolationException : Exception
{
    public UniqueConstraintViolationException(string? constraintName, Exception innerException)
        : base($"Unique constraint '{constraintName}' was violated.", innerException) => ConstraintName = constraintName;

    public UniqueConstraintViolationException()
    {
    }

    public UniqueConstraintViolationException(string message)
        : base(message)
    {
    }

    public string? ConstraintName { get; }
}

/// <summary>Runs a use case body and converts domain and unique-constraint failures into errors.</summary>
public static class UseCase
{
    public static async Task<Result<T>> Run<T>(Func<Task<Result<T>>> body)
    {
        ArgumentNullException.ThrowIfNull(body);
        try
        {
            return await body().ConfigureAwait(false);
        }
        catch (DomainException exception)
        {
            return CatalogErrors.FromDomain(exception);
        }
        catch (UniqueConstraintViolationException exception)
        {
            return CatalogErrors.FromUniqueViolation(exception);
        }
    }

    public static async Task<Result> Run(Func<Task<Result>> body)
    {
        ArgumentNullException.ThrowIfNull(body);
        try
        {
            return await body().ConfigureAwait(false);
        }
        catch (DomainException exception)
        {
            return CatalogErrors.FromDomain(exception);
        }
        catch (UniqueConstraintViolationException exception)
        {
            return CatalogErrors.FromUniqueViolation(exception);
        }
    }
}

using OnlineShop.Modules.Catalog.Domain.Brands;
using OnlineShop.Modules.Catalog.Domain.Categories;
using OnlineShop.Modules.Catalog.Domain.Media;
using OnlineShop.Modules.Catalog.Domain.Products;

namespace OnlineShop.Modules.Catalog.Application.Abstractions;

// Ports implemented by Catalog.Infrastructure. "ForUpdate"/"ForShare" methods take PostgreSQL row locks and
// must run inside a transaction. Lock order: brand (share) → product (update) → its variants/media rows.
// Plain Get methods return untracked snapshots; "Tracked" methods return entities saved by SaveChangesAsync.

public interface IBrandRepository
{
    Task<Brand?> GetByIdAsync(Guid brandId, CancellationToken cancellationToken);

    Task<Brand?> GetByIdForUpdateAsync(Guid brandId, CancellationToken cancellationToken);

    /// <summary>FOR SHARE: keeps the brand from being archived until the product write commits.</summary>
    Task<Brand?> GetByIdForShareAsync(Guid brandId, CancellationToken cancellationToken);

    Task<Brand?> GetBySlugAsync(string slug, CancellationToken cancellationToken);

    void Add(Brand brand);
}

public interface ICategoryRepository
{
    Task<Category?> GetByIdForUpdateAsync(Guid categoryId, CancellationToken cancellationToken);

    /// <summary>The category and all its ancestors (root last). Read under the hierarchy lock for cycle checks.</summary>
    Task<IReadOnlyList<Guid>> GetSelfAndAncestorIdsAsync(Guid categoryId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Category>> GetByIdsAsync(IReadOnlyCollection<Guid> categoryIds, CancellationToken cancellationToken);

    void Add(Category category);
}

/// <summary>Serializes category parent changes so two concurrent moves cannot form a cycle.</summary>
public interface ICategoryHierarchyLock
{
    /// <summary>Takes a transaction-scoped lock; released on commit/rollback.</summary>
    Task AcquireAsync(CancellationToken cancellationToken);
}

public interface IProductRepository
{
    Task<Product?> GetByIdAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>Locks the product row: the owner lock for publish/archive, variant and media changes.</summary>
    Task<Product?> GetByIdForUpdateAsync(Guid productId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetCategoryIdsAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>Replaces the product's category memberships (call under the product lock).</summary>
    Task ReplaceCategoriesAsync(Guid productId, IReadOnlyCollection<Guid> categoryIds, DateTimeOffset now, CancellationToken cancellationToken);

    void Add(Product product);
}

public interface IVariantRepository
{
    Task<ProductVariant?> GetAsync(Guid variantId, CancellationToken cancellationToken);

    Task<ProductVariant?> GetTrackedAsync(Guid variantId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ProductVariant>> ListTrackedByProductAsync(Guid productId, CancellationToken cancellationToken);

    Task<bool> AnyActiveAsync(Guid productId, CancellationToken cancellationToken);

    void Add(ProductVariant variant);
}

public interface IMediaRepository
{
    Task<ProductMedia?> GetAsync(Guid mediaId, CancellationToken cancellationToken);

    /// <summary>Tracked read; call under the owner (product) lock and only once per scope.</summary>
    Task<ProductMedia?> GetTrackedAsync(Guid mediaId, CancellationToken cancellationToken);

    /// <summary>The ACTIVE primary image of the scope (shared gallery when <paramref name="variantId"/> is null).</summary>
    Task<ProductMedia?> GetActivePrimaryTrackedAsync(Guid productId, Guid? variantId, CancellationToken cancellationToken);

    /// <summary>All non-deleted images of a product (admin view).</summary>
    Task<IReadOnlyList<ProductMedia>> ListByProductAsync(Guid productId, CancellationToken cancellationToken);

    void Add(ProductMedia media);
}

public interface ICatalogTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}

public interface ICatalogUnitOfWork
{
    Task<ICatalogTransaction> BeginTransactionAsync(CancellationToken cancellationToken);

    /// <summary>Saves tracked changes and outbox messages. Throws <see cref="Common.UniqueConstraintViolationException"/> on unique violations.</summary>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>Publishes messages through the Catalog Bus Outbox: they are stored with the next save and sent after commit.</summary>
public interface ICatalogMessagePublisher
{
    Task PublishAsync<T>(T message, CancellationToken cancellationToken)
        where T : class;
}

/// <summary>Object storage for product image binaries. Implementations never run inside a DB transaction.</summary>
public interface IProductMediaStorage
{
    /// <summary>Looks up the source object (type and size) before a row is created.</summary>
    /// <exception cref="MediaStorageException">Invalid reference, missing object, or storage unreachable.</exception>
    Task<StoredObjectInfo> DescribeAsync(string sourceReference, CancellationToken cancellationToken);

    /// <summary>A stable, unique storage key for this media row and source.</summary>
    string CreateStorageKey(string sourceReference, Guid mediaId);

    /// <summary>Makes sure the object exists under <paramref name="storageKey"/>; idempotent.</summary>
    Task EnsureStoredAsync(string storageKey, CancellationToken cancellationToken);

    /// <summary>Deletes the object; an already-missing object counts as deleted. Idempotent.</summary>
    Task DeleteAsync(string storageKey, CancellationToken cancellationToken);

    /// <summary>Public URL used by the storefront.</summary>
    string GetPublicUrl(string storageKey);
}

public sealed record StoredObjectInfo(string MimeType, long SizeBytes);

public enum MediaStorageFailure
{
    InvalidReference = 1,
    NotFound = 2,
    Unavailable = 3,
}

public sealed class MediaStorageException : Exception
{
    public MediaStorageException(MediaStorageFailure failure, string message, Exception? innerException = null)
        : base(message, innerException) => Failure = failure;

    public MediaStorageException()
        : this(MediaStorageFailure.Unavailable, "Media storage failed.")
    {
    }

    public MediaStorageException(string message)
        : this(MediaStorageFailure.Unavailable, message)
    {
    }

    public MediaStorageException(string message, Exception innerException)
        : this(MediaStorageFailure.Unavailable, message, innerException)
    {
    }

    public MediaStorageFailure Failure { get; }
}

/// <summary>
/// Stock availability of variants, owned by Inventory. Until Phase 03 provides the Inventory contract the
/// adapter reports <see cref="VariantAvailability.Unknown"/>.
/// </summary>
public interface IVariantAvailabilityReader
{
    Task<IReadOnlyDictionary<Guid, VariantAvailability>> GetAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken cancellationToken);
}

public sealed record VariantAvailability(string Status, int? AvailableQuantity)
{
    public const string UnknownStatus = "UNKNOWN";
    public const string InStockStatus = "IN_STOCK";
    public const string OutOfStockStatus = "OUT_OF_STOCK";

    public static VariantAvailability Unknown { get; } = new(UnknownStatus, null);
}

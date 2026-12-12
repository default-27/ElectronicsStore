using OnlineShop.Modules.Catalog.Domain.Common;

namespace OnlineShop.Modules.Catalog.Domain.Media;

public enum MediaStatus
{
    /// <summary>Row created with a stable storage key; never shown publicly.</summary>
    PendingUpload = 1,

    /// <summary>Storage confirmed the object.</summary>
    Active = 2,

    /// <summary>Removal requested; the object still has to be deleted from storage.</summary>
    DeletionPending = 3,

    Deleted = 4,
}

public static class MediaStatusCodes
{
    public const string PendingUpload = "PENDING_UPLOAD";
    public const string Active = "ACTIVE";
    public const string DeletionPending = "DELETION_PENDING";
    public const string Deleted = "DELETED";

    public static string ToCode(MediaStatus status) => status switch
    {
        MediaStatus.PendingUpload => PendingUpload,
        MediaStatus.Active => Active,
        MediaStatus.DeletionPending => DeletionPending,
        MediaStatus.Deleted => Deleted,
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };

    public static MediaStatus FromCode(string code) => code switch
    {
        PendingUpload => MediaStatus.PendingUpload,
        Active => MediaStatus.Active,
        DeletionPending => MediaStatus.DeletionPending,
        Deleted => MediaStatus.Deleted,
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Unknown media status."),
    };
}

/// <summary>
/// Metadata of one product image; the binary lives in external storage under <see cref="StorageKey"/>.
/// <see cref="IsPrimary"/> on a pending row records the request to become primary once activated; at most
/// one ACTIVE primary exists per product (shared gallery) and per variant (partial unique indexes).
/// </summary>
public sealed class ProductMedia
{
    public const int StorageKeyMaxLength = 500;
    public const int MimeTypeMaxLength = 100;
    public const int AltTextMaxLength = 300;

    private ProductMedia()
    {
        StorageKey = string.Empty;
        MimeType = string.Empty;
    }

    public Guid Id { get; private set; }

    public Guid ProductId { get; private set; }

    /// <summary>Set for a variant-specific image; must belong to <see cref="ProductId"/>.</summary>
    public Guid? VariantId { get; private set; }

    public string StorageKey { get; private set; }

    public string MimeType { get; private set; }

    public long FileSizeBytes { get; private set; }

    public string? AltText { get; private set; }

    public int DisplayOrder { get; private set; }

    public bool IsPrimary { get; private set; }

    public MediaStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public bool IsActive => Status == MediaStatus.Active;

    public static ProductMedia CreatePending(
        Guid id,
        Guid productId,
        Guid? variantId,
        string storageKey,
        string mimeType,
        long fileSizeBytes,
        string? altText,
        int displayOrder,
        bool requestPrimary,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(mimeType);
        if (storageKey.Length > StorageKeyMaxLength)
        {
            throw new DomainException("storage_key_too_long", "Storage key is too long.");
        }

        if (fileSizeBytes <= 0)
        {
            throw new DomainException("file_size_invalid", "File size must be positive.", field: "fileSizeBytes");
        }

        var media = new ProductMedia
        {
            Id = id,
            ProductId = productId,
            VariantId = variantId,
            StorageKey = storageKey,
            MimeType = mimeType,
            FileSizeBytes = fileSizeBytes,
            IsPrimary = requestPrimary,
            Status = MediaStatus.PendingUpload,
            CreatedAt = now,
        };
        media.UpdateDetails(altText, displayOrder, now);
        return media;
    }

    public void UpdateDetails(string? altText, int displayOrder, DateTimeOffset now)
    {
        if (displayOrder < 0)
        {
            throw new DomainException("display_order_invalid", "Display order must be zero or greater.", field: "displayOrder");
        }

        AltText = Text.Optional(altText, AltTextMaxLength, "altText", "Alt text");
        DisplayOrder = displayOrder;
        UpdatedAt = now;
    }

    /// <summary>Storage confirmed the object. Idempotent for an already-active row.</summary>
    public void Activate(DateTimeOffset now)
    {
        if (Status == MediaStatus.Active)
        {
            return;
        }

        if (Status != MediaStatus.PendingUpload)
        {
            throw new DomainException("media_not_pending", "Only a pending image can be activated.", DomainErrorKind.Conflict);
        }

        Status = MediaStatus.Active;
        UpdatedAt = now;
    }

    public void MakePrimary(DateTimeOffset now)
    {
        if (Status is MediaStatus.DeletionPending or MediaStatus.Deleted)
        {
            throw new DomainException("media_deleted", "A deleted image cannot become primary.", DomainErrorKind.Conflict);
        }

        IsPrimary = true;
        UpdatedAt = now;
    }

    public void DemotePrimary(DateTimeOffset now)
    {
        if (!IsPrimary)
        {
            return;
        }

        IsPrimary = false;
        UpdatedAt = now;
    }

    /// <summary>First deletion step; the storage key is kept until storage cleanup completes.</summary>
    public void MarkDeletionPending(DateTimeOffset now)
    {
        if (Status is MediaStatus.DeletionPending or MediaStatus.Deleted)
        {
            return;
        }

        Status = MediaStatus.DeletionPending;
        IsPrimary = false;
        UpdatedAt = now;
    }

    public void MarkDeleted(DateTimeOffset now)
    {
        if (Status == MediaStatus.Deleted)
        {
            return;
        }

        if (Status != MediaStatus.DeletionPending)
        {
            throw new DomainException("media_not_deleting", "Request deletion before completing it.", DomainErrorKind.Conflict);
        }

        Status = MediaStatus.Deleted;
        DeletedAt = now;
        UpdatedAt = now;
    }
}

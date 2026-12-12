using OnlineShop.Modules.Catalog.Application.Abstractions;
using OnlineShop.Modules.Catalog.Application.Common;
using OnlineShop.Modules.Catalog.Application.Products;
using OnlineShop.Modules.Catalog.Domain.Media;

namespace OnlineShop.Modules.Catalog.Application.Media;

/// <param name="SourceReference">Storage-provider reference of the image (an Unsplash photo ID in this phase).</param>
public sealed record MediaInput(string? SourceReference, Guid? VariantId, string? AltText, int? DisplayOrder, bool IsPrimary);

public sealed record MediaDetailsInput(string? AltText, int? DisplayOrder);

/// <summary>
/// Product image metadata lifecycle. Storage calls never run inside a transaction:
/// <list type="number">
/// <item>describe the source (type/size) and validate it;</item>
/// <item>commit a PENDING_UPLOAD row with a stable storage key;</item>
/// <item>ensure the object is stored;</item>
/// <item>under the product (owner) row lock, demote the scope's previous primary when this one is primary, then activate.</item>
/// </list>
/// A failure after step 2 leaves the row PENDING_UPLOAD (never public); <see cref="RetryAsync"/> repeats the same key.
/// Deletion goes ACTIVE → DELETION_PENDING → (storage delete; missing counts as deleted) → DELETED.
/// </summary>
public sealed class MediaAdminService(
    IProductRepository products,
    IVariantRepository variants,
    IMediaRepository media,
    IProductMediaStorage storage,
    ICatalogUnitOfWork unitOfWork,
    CatalogOptions options,
    TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<MediaAdminView>>> ListAsync(Guid productId, CancellationToken cancellationToken)
    {
        if (await products.GetByIdAsync(productId, cancellationToken).ConfigureAwait(false) is null)
        {
            return CatalogErrors.ProductNotFound;
        }

        var items = await media.ListByProductAsync(productId, cancellationToken).ConfigureAwait(false);
        return items.Select(m => MediaAdminView.From(m, storage)).ToList();
    }

    public async Task<Result<MediaAdminView>> AddAsync(Guid productId, MediaInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.SourceReference))
        {
            return CatalogErrors.MediaSourceInvalid with { Message = "An image reference is required." };
        }

        if (await products.GetByIdAsync(productId, cancellationToken).ConfigureAwait(false) is null)
        {
            return CatalogErrors.ProductNotFound;
        }

        if (input.VariantId is { } variantId
            && (await variants.GetAsync(variantId, cancellationToken).ConfigureAwait(false))?.ProductId != productId)
        {
            return CatalogErrors.MediaVariantInvalid;
        }

        // 1. Describe and validate the source before anything is stored.
        StoredObjectInfo info;
        try
        {
            info = await storage.DescribeAsync(input.SourceReference.Trim(), cancellationToken).ConfigureAwait(false);
        }
        catch (MediaStorageException exception)
        {
            return ToError(exception);
        }

        if (!options.Media.AllowedMimeTypes.Contains(info.MimeType, StringComparer.OrdinalIgnoreCase))
        {
            return CatalogErrors.MediaTypeNotAllowed;
        }

        if (info.SizeBytes <= 0 || info.SizeBytes > options.Media.MaxFileSizeBytes)
        {
            return CatalogErrors.MediaTooLarge;
        }

        // 2. Commit the pending row with its stable storage key.
        var created = await UseCase.Run<Guid>(async () =>
        {
            var now = clock.GetUtcNow();
            var mediaId = Guid.CreateVersion7(now);
            var row = ProductMedia.CreatePending(
                mediaId,
                productId,
                input.VariantId,
                storage.CreateStorageKey(input.SourceReference.Trim(), mediaId),
                info.MimeType,
                info.SizeBytes,
                input.AltText,
                input.DisplayOrder ?? 0,
                input.IsPrimary,
                now);
            media.Add(row);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return mediaId;
        }).ConfigureAwait(false);

        if (!created.IsSuccess)
        {
            return created.Error!;
        }

        // 3 + 4.
        return await CompleteUploadAsync(productId, created.Value, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Retries a stuck PENDING_UPLOAD (same key) or DELETION_PENDING row; idempotent otherwise.</summary>
    public async Task<Result<MediaAdminView>> RetryAsync(Guid productId, Guid mediaId, CancellationToken cancellationToken)
    {
        var row = await media.GetAsync(mediaId, cancellationToken).ConfigureAwait(false);
        if (row is null || row.ProductId != productId)
        {
            return CatalogErrors.MediaNotFound;
        }

        return row.Status switch
        {
            MediaStatus.PendingUpload => await CompleteUploadAsync(productId, mediaId, cancellationToken).ConfigureAwait(false),
            MediaStatus.DeletionPending => await CompleteDeletionAsync(productId, mediaId, cancellationToken).ConfigureAwait(false),
            _ => MediaAdminView.From(row, storage),
        };
    }

    public Task<Result<MediaAdminView>> UpdateDetailsAsync(
        Guid productId, Guid mediaId, MediaDetailsInput input, CancellationToken cancellationToken) =>
        UnderOwnerLock(
            productId,
            mediaId,
            (row, now) =>
            {
                ArgumentNullException.ThrowIfNull(input);
                row.UpdateDetails(input.AltText, input.DisplayOrder ?? row.DisplayOrder, now);
                return Task.FromResult<UseCaseError?>(null);
            },
            cancellationToken);

    /// <summary>Replaces the primary image of the row's scope (shared gallery or its variant).</summary>
    public Task<Result<MediaAdminView>> SetPrimaryAsync(Guid productId, Guid mediaId, CancellationToken cancellationToken) =>
        UnderOwnerLock(
            productId,
            mediaId,
            async (row, now) =>
            {
                if (!row.IsActive)
                {
                    return CatalogErrors.MediaNotActive;
                }

                await PromoteAsync(row, now, cancellationToken).ConfigureAwait(false);
                return null;
            },
            cancellationToken);

    public async Task<Result<MediaAdminView>> DeleteAsync(Guid productId, Guid mediaId, CancellationToken cancellationToken)
    {
        var marked = await UnderOwnerLock(
            productId,
            mediaId,
            (row, now) =>
            {
                row.MarkDeletionPending(now);
                return Task.FromResult<UseCaseError?>(null);
            },
            cancellationToken).ConfigureAwait(false);

        return marked.IsSuccess ? await CompleteDeletionAsync(productId, mediaId, cancellationToken).ConfigureAwait(false) : marked;
    }

    private async Task<Result<MediaAdminView>> CompleteUploadAsync(Guid productId, Guid mediaId, CancellationToken cancellationToken)
    {
        var row = await media.GetAsync(mediaId, cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            return CatalogErrors.MediaNotFound;
        }

        try
        {
            await storage.EnsureStoredAsync(row.StorageKey, cancellationToken).ConfigureAwait(false);
        }
        catch (MediaStorageException exception)
        {
            return ToError(exception);
        }

        return await UnderOwnerLock(
            productId,
            mediaId,
            async (locked, now) =>
            {
                if (locked.Status != MediaStatus.PendingUpload)
                {
                    return null; // already completed by a concurrent retry
                }

                if (locked.IsPrimary)
                {
                    await DemoteCurrentPrimaryAsync(locked, now, cancellationToken).ConfigureAwait(false);
                }

                locked.Activate(now);
                return null;
            },
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<MediaAdminView>> CompleteDeletionAsync(Guid productId, Guid mediaId, CancellationToken cancellationToken)
    {
        var row = await media.GetAsync(mediaId, cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            return CatalogErrors.MediaNotFound;
        }

        try
        {
            await storage.DeleteAsync(row.StorageKey, cancellationToken).ConfigureAwait(false);
        }
        catch (MediaStorageException exception)
        {
            return ToError(exception);
        }

        return await UnderOwnerLock(
            productId,
            mediaId,
            (locked, now) =>
            {
                if (locked.Status == MediaStatus.DeletionPending)
                {
                    locked.MarkDeleted(now);
                }

                return Task.FromResult<UseCaseError?>(null);
            },
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs a change on the media row while holding the product row lock (the owner lock for both shared and
    /// variant galleries), so concurrent primary replacements serialize.
    /// </summary>
    private Task<Result<MediaAdminView>> UnderOwnerLock(
        Guid productId,
        Guid mediaId,
        Func<ProductMedia, DateTimeOffset, Task<UseCaseError?>> change,
        CancellationToken cancellationToken) =>
        UseCase.Run<MediaAdminView>(async () =>
        {
            var now = clock.GetUtcNow();
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            if (await products.GetByIdForUpdateAsync(productId, cancellationToken).ConfigureAwait(false) is null)
            {
                return CatalogErrors.ProductNotFound;
            }

            var row = await media.GetTrackedAsync(mediaId, cancellationToken).ConfigureAwait(false);
            if (row is null || row.ProductId != productId || row.Status == MediaStatus.Deleted)
            {
                return CatalogErrors.MediaNotFound;
            }

            if (await change(row, now).ConfigureAwait(false) is { } error)
            {
                return error;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return MediaAdminView.From(row, storage);
        });

    private async Task PromoteAsync(ProductMedia row, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (row.IsPrimary)
        {
            return;
        }

        await DemoteCurrentPrimaryAsync(row, now, cancellationToken).ConfigureAwait(false);
        row.MakePrimary(now);
    }

    /// <summary>Demotes and flushes the previous ACTIVE primary first, so the partial unique index never sees two.</summary>
    private async Task DemoteCurrentPrimaryAsync(ProductMedia row, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var current = await media.GetActivePrimaryTrackedAsync(row.ProductId, row.VariantId, cancellationToken).ConfigureAwait(false);
        if (current is not null && current.Id != row.Id)
        {
            current.DemotePrimary(now);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static UseCaseError ToError(MediaStorageException exception) => exception.Failure switch
    {
        MediaStorageFailure.InvalidReference => CatalogErrors.MediaSourceInvalid,
        MediaStorageFailure.NotFound => CatalogErrors.MediaSourceNotFound,
        _ => CatalogErrors.MediaStorageUnavailable,
    };
}

using System.Net;
using System.Text.RegularExpressions;
using OnlineShop.Modules.Catalog.Application.Abstractions;

namespace OnlineShop.Modules.Catalog.Infrastructure.Media;

/// <summary>
/// <see cref="IProductMediaStorage"/> for images hotlinked from the Unsplash CDN (images.unsplash.com), as the
/// Unsplash guidelines require. The object already lives at Unsplash, so storing is a no-op and deleting only
/// drops our reference. No Unsplash API key is used. Calls are bounded by the typed client's timeout and never
/// run inside a database transaction.
/// </summary>
internal sealed partial class UnsplashMediaStorage(HttpClient http) : IProductMediaStorage
{
    public const string CdnBaseAddress = "https://images.unsplash.com/";
    private const string KeyPrefix = "unsplash/";

    /// <summary>Upper bound for counting the body when the CDN omits Content-Length.</summary>
    private const long MaxCountedBytes = 50L * 1024 * 1024;

    public async Task<StoredObjectInfo> DescribeAsync(string sourceReference, CancellationToken cancellationToken)
    {
        var photoId = ParsePhotoId(sourceReference)
            ?? throw new MediaStorageException(MediaStorageFailure.InvalidReference, "Not an Unsplash photo ID or images.unsplash.com URL.");
        var path = new Uri($"photo-{photoId}", UriKind.Relative);

        try
        {
            using (var head = new HttpRequestMessage(HttpMethod.Head, path))
            using (var response = await http.SendAsync(head, cancellationToken).ConfigureAwait(false))
            {
                EnsureFound(response);
                if (response.Content.Headers.ContentLength is > 0 and var length)
                {
                    return new StoredObjectInfo(MimeType(response), length);
                }
            }

            // No Content-Length on HEAD: count the body (bounded).
            using var get = await http.GetAsync(path, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            EnsureFound(get);
            var stream = await get.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using (stream.ConfigureAwait(false))
            {
                var buffer = new byte[81920];
                long total = 0;
                int read;
                while ((read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    total += read;
                    if (total > MaxCountedBytes)
                    {
                        break;
                    }
                }

                return new StoredObjectInfo(MimeType(get), total);
            }
        }
        catch (HttpRequestException exception)
        {
            throw new MediaStorageException(MediaStorageFailure.Unavailable, "Unsplash CDN request failed.", exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new MediaStorageException(MediaStorageFailure.Unavailable, "Unsplash CDN request timed out.", exception);
        }
    }

    public string CreateStorageKey(string sourceReference, Guid mediaId)
    {
        var photoId = ParsePhotoId(sourceReference)
            ?? throw new MediaStorageException(MediaStorageFailure.InvalidReference, "Not an Unsplash photo ID.");
        return $"{KeyPrefix}{photoId}/{mediaId:N}";
    }

    /// <summary>The CDN already holds the object.</summary>
    public Task EnsureStoredAsync(string storageKey, CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>Nothing to delete remotely; removing our reference is the deletion.</summary>
    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken) => Task.CompletedTask;

    public string GetPublicUrl(string storageKey)
    {
        ArgumentNullException.ThrowIfNull(storageKey);
        if (!storageKey.StartsWith(KeyPrefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Unsupported storage key.");
        }

        var photoId = storageKey[KeyPrefix.Length..].Split('/')[0];
        return $"{CdnBaseAddress}photo-{photoId}";
    }

    /// <summary>Accepts a bare photo ID (<c>1496181133206-80ce9b88a853</c>) or an images.unsplash.com photo URL.</summary>
    internal static string? ParsePhotoId(string? reference)
    {
        var value = reference?.Trim() ?? string.Empty;
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            if (uri.Scheme != Uri.UriSchemeHttps || uri.Host != "images.unsplash.com" || !uri.AbsolutePath.StartsWith("/photo-", StringComparison.Ordinal))
            {
                return null;
            }

            value = uri.AbsolutePath["/photo-".Length..];
        }

        return PhotoIdPattern().IsMatch(value) ? value : null;
    }

    private static void EnsureFound(HttpResponseMessage response)
    {
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
        {
            throw new MediaStorageException(MediaStorageFailure.NotFound, "The Unsplash photo does not exist.");
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new MediaStorageException(MediaStorageFailure.Unavailable, $"Unsplash CDN answered {(int)response.StatusCode}.");
        }
    }

    private static string MimeType(HttpResponseMessage response) =>
        response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";

    [GeneratedRegex("^[0-9]{9,14}-[0-9a-f]{10,14}$", RegexOptions.CultureInvariant)]
    private static partial Regex PhotoIdPattern();
}

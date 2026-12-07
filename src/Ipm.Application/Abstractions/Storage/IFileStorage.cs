using Ipm.Domain.Common;

namespace Ipm.Application.Abstractions.Storage;

/// <summary>
/// Object storage for file bytes (any S3 compatible service: SeaweedFS, MinIO, AWS). Every method answers with a <see cref="Result"/>: an unreachable store is
/// <c>File.StorageUnavailable</c> (503), a missing object is <c>File.NotFound</c>.
/// </summary>
public interface IFileStorage
{
    Task<Result> PutAsync(string key, Stream content, string contentType, CancellationToken cancellationToken);

    /// <summary>The object's bytes; the caller disposes the stream.</summary>
    Task<Result<Stream>> OpenReadAsync(string key, CancellationToken cancellationToken);

    /// <summary>Deleting an object that is already gone is a success.</summary>
    Task<Result> DeleteAsync(string key, CancellationToken cancellationToken);

    /// <summary>
    /// A signed address, valid for <paramref name="validFor"/>, that downloads the object as an attachment named <paramref name="downloadName"/>
    /// (<c>response-content-disposition</c>, RFC 5987) of type <c>application/octet-stream</c>, so a browser never opens or runs it. It is built
    /// against the store's public address. The object is checked first: a missing one is <c>File.NotFound</c>, a store that does not answer
    /// <c>File.StorageUnavailable</c>.
    /// </summary>
    Task<Result<DownloadLink>> CreateDownloadLinkAsync(string key, string downloadName, TimeSpan validFor, CancellationToken cancellationToken);
}

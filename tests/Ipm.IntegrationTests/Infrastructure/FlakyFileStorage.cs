using Ipm.Application.Abstractions.Storage;
using Ipm.Domain.Common;
using Ipm.Domain.Files;

namespace Ipm.IntegrationTests.Infrastructure;

/// <summary>
/// The real file store, except that the put number <paramref name="failingPut"/> (1 based) answers "unavailable" without storing anything.
/// It remembers what was put and what was deleted, to see that an upload that fails halfway removes what it already stored (spec 13 R8).
/// </summary>
internal sealed class FlakyFileStorage(IFileStorage inner, int failingPut) : IFileStorage
{
    private int _puts;

    public List<string> Put { get; } = [];

    public List<string> Deleted { get; } = [];

    public async Task<Result> PutAsync(string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        if (Interlocked.Increment(ref _puts) == failingPut)
        {
            return FileErrors.StorageUnavailable;
        }

        var result = await inner.PutAsync(key, content, contentType, cancellationToken);
        if (result.IsSuccess)
        {
            Put.Add(key);
        }

        return result;
    }

    public Task<Result<Stream>> OpenReadAsync(string key, CancellationToken cancellationToken) => inner.OpenReadAsync(key, cancellationToken);

    public async Task<Result> DeleteAsync(string key, CancellationToken cancellationToken)
    {
        var result = await inner.DeleteAsync(key, cancellationToken);
        Deleted.Add(key);
        return result;
    }

    public Task<Result<DownloadLink>> CreateDownloadLinkAsync(string key, string downloadName, TimeSpan validFor, CancellationToken cancellationToken) =>
        inner.CreateDownloadLinkAsync(key, downloadName, validFor, cancellationToken);
}

using System.Net;
using Ipm.Application.Abstractions.Storage;
using Ipm.Domain.Files;
using Ipm.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Ipm.IntegrationTests.Organization;

/// <summary>
/// <c>S3FileStorage</c> (spec 13 R10) against the real S3 store of the test run: put, a signed download link built for the public address that the
/// browser follows (bytes and attachment headers), and the failures. The store is SeaweedFS (the image MinIO no longer publishes).
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class S3FileStorageTests(ApiFactory factory)
{
    private IFileStorage Storage => factory.Services.GetRequiredService<IFileStorage>();

    [Fact]
    public async Task A_signed_link_downloads_the_same_bytes_as_an_attachment_named_like_the_file()
    {
        var key = $"tests/s3/{Guid.NewGuid():N}";
        byte[] content = [.. Enumerable.Range(0, 100_000).Select(i => (byte)(i % 251))];
        using (var stream = new MemoryStream(content))
        {
            Assert.True((await Storage.PutAsync(key, stream, "text/html", CancellationToken.None)).IsSuccess);
        }

        const string name = "تقرير النتائج v2 (final).hex";
        var before = DateTimeOffset.UtcNow;
        var link = await Storage.CreateDownloadLinkAsync(key, name, TimeSpan.FromMinutes(5), CancellationToken.None);
        Assert.True(link.IsSuccess);
        Assert.InRange(link.Value.ExpiresAt - before, TimeSpan.FromMinutes(4.9), TimeSpan.FromMinutes(5.1));

        using var plain = new HttpClient();
        using var response = await plain.GetAsync(link.Value.Url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(content, await response.Content.ReadAsByteArrayAsync());
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal(name, response.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.Equal("application/octet-stream", response.Content.Headers.ContentType?.MediaType);

        // Only the object this link was signed for: the same signature does not open another key.
        var other = new UriBuilder(link.Value.Url) { Path = link.Value.Url.AbsolutePath[..^key.Length] + "tests/s3/other" }.Uri;
        using var forged = await plain.GetAsync(other);
        Assert.NotEqual(HttpStatusCode.OK, forged.StatusCode);

        Assert.True((await Storage.DeleteAsync(key, CancellationToken.None)).IsSuccess);
        Assert.True((await Storage.DeleteAsync(key, CancellationToken.None)).IsSuccess);
    }

    [Fact]
    public async Task A_missing_object_has_no_link()
    {
        var link = await Storage.CreateDownloadLinkAsync($"tests/s3/{Guid.NewGuid():N}", "x.bin", TimeSpan.FromMinutes(5), CancellationToken.None);
        Assert.True(link.IsFailure);
        Assert.Equal(FileErrors.NotFound, link.Error);
    }

    [Fact]
    public async Task The_link_is_signed_for_the_public_address_while_the_store_is_reached_at_its_own()
    {
        var key = $"tests/s3/{Guid.NewGuid():N}";
        using (var stream = new MemoryStream([1, 2, 3]))
        {
            Assert.True((await Storage.PutAsync(key, stream, "application/octet-stream", CancellationToken.None)).IsSuccess);
        }

        await using var host = factory.WithWebHostBuilder(builder => builder.UseSetting("Storage:PublicEndpoint", "https://files.example.test:9443"));
        var link = await host.Services.GetRequiredService<IFileStorage>().CreateDownloadLinkAsync(key, "a.bin", TimeSpan.FromMinutes(5), CancellationToken.None);

        Assert.True(link.IsSuccess);
        Assert.Equal("https", link.Value.Url.Scheme);
        Assert.Equal("files.example.test", link.Value.Url.Host);
        Assert.Equal(9443, link.Value.Url.Port);
        await Storage.DeleteAsync(key, CancellationToken.None);
    }
}

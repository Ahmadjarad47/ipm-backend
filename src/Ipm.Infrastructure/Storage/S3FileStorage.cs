using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Ipm.Application.Abstractions.Storage;
using Ipm.Domain.Common;
using Ipm.Domain.Files;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ipm.Infrastructure.Storage;

/// <summary>
/// <see cref="IFileStorage"/> over the S3 API (SeaweedFS, MinIO, AWS or any compatible store). The bucket is created on first use. Any failure to reach the store, or a store
/// error, becomes <c>File.StorageUnavailable</c> and is logged; the caller's own cancellation is not swallowed.
/// </summary>
internal sealed class S3FileStorage(IOptions<StorageOptions> options, ILogger<S3FileStorage> logger) : IFileStorage, IDisposable
{
    private readonly StorageOptions _options = options.Value;
    private readonly SemaphoreSlim _bucketLock = new(1, 1);
    private AmazonS3Client? _client;
    private AmazonS3Client? _publicClient;
    private bool _bucketReady;

    public async Task<Result> PutAsync(string key, Stream content, string contentType, CancellationToken cancellationToken) =>
        await RunAsync(async client =>
        {
            await EnsureBucketAsync(client, cancellationToken);
            await client.PutObjectAsync(
                new PutObjectRequest { BucketName = _options.Bucket, Key = key, InputStream = content, ContentType = contentType, AutoCloseStream = false }, cancellationToken);
        });

    public async Task<Result<Stream>> OpenReadAsync(string key, CancellationToken cancellationToken)
    {
        Stream? stream = null;
        var result = await RunAsync(async client =>
        {
            await EnsureBucketAsync(client, cancellationToken);
            var response = await client.GetObjectAsync(_options.Bucket, key, cancellationToken);
            stream = response.ResponseStream;
        });
        return result.IsFailure ? result.Error : stream!;
    }

    public async Task<Result> DeleteAsync(string key, CancellationToken cancellationToken) =>
        await RunAsync(async client =>
        {
            await EnsureBucketAsync(client, cancellationToken);
            await client.DeleteObjectAsync(_options.Bucket, key, cancellationToken);
        });

    public async Task<Result<DownloadLink>> CreateDownloadLinkAsync(string key, string downloadName, TimeSpan validFor, CancellationToken cancellationToken)
    {
        // The object is looked at first, so a store that is down (or an object removed by hand) shows here and not when the user clicks.
        var found = await RunAsync(client => client.GetObjectMetadataAsync(_options.Bucket, key, cancellationToken));
        if (found.IsFailure)
        {
            return found.Error;
        }

        var expires = DateTime.UtcNow.Add(validFor);
        var publicUrl = _options.PublicEndpoint.Length > 0 ? _options.PublicEndpoint : _options.Endpoint;
        var request = new GetPreSignedUrlRequest
        {
            BucketName = _options.Bucket,
            Key = key,
            Verb = HttpVerb.GET,
            Expires = expires,
            Protocol = publicUrl.StartsWith("https", StringComparison.OrdinalIgnoreCase) ? Protocol.HTTPS : Protocol.HTTP,
            ResponseHeaderOverrides = new ResponseHeaderOverrides
            {
                ContentDisposition = AttachmentDisposition(downloadName),
                ContentType = "application/octet-stream",
            },
        };

        try
        {
            var url = await PublicClient(publicUrl).GetPreSignedURLAsync(request);
            return new DownloadLink(new Uri(url), new DateTimeOffset(expires, TimeSpan.Zero));
        }
        catch (Exception ex) when (ex is AmazonServiceException or AmazonClientException)
        {
            logger.LogError(ex, "Signing a download link failed");
            return FileErrors.StorageUnavailable;
        }
    }

    /// <summary>RFC 5987: <c>attachment; filename*=UTF-8''&lt;percent encoded name&gt;</c>.</summary>
    internal static string AttachmentDisposition(string fileName) => $"attachment; filename*=UTF-8''{Uri.EscapeDataString(fileName)}";

    public void Dispose()
    {
        _client?.Dispose();
        _publicClient?.Dispose();
        _bucketLock.Dispose();
    }

    private async Task<Result> RunAsync(Func<AmazonS3Client, Task> action)
    {
        if (!_options.IsConfigured)
        {
            return FileErrors.StorageUnavailable;
        }

        try
        {
            await action(Client());
            return Result.Success();
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return FileErrors.NotFound;
        }
        catch (Exception ex) when (ex is AmazonServiceException or AmazonClientException or HttpRequestException or IOException)
        {
            logger.LogError(ex, "Object storage call failed");
            return FileErrors.StorageUnavailable;
        }
    }

    private AmazonS3Client Client() => _client ??= new AmazonS3Client(
        new BasicAWSCredentials(_options.AccessKey, _options.SecretKey),
        new AmazonS3Config
        {
            ServiceURL = _options.Endpoint,
            ForcePathStyle = true,
            AuthenticationRegion = _options.Region,
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
            MaxErrorRetry = 1,
        });

    /// <summary>The client that signs download links: the same store, but at the address the user's browser reaches (it is part of the signature).</summary>
    private AmazonS3Client PublicClient(string publicUrl) => _publicClient ??= new AmazonS3Client(
        new BasicAWSCredentials(_options.AccessKey, _options.SecretKey),
        new AmazonS3Config
        {
            ServiceURL = publicUrl,
            ForcePathStyle = true,
            AuthenticationRegion = _options.Region,
        });

    private async Task EnsureBucketAsync(AmazonS3Client client, CancellationToken cancellationToken)
    {
        if (_bucketReady)
        {
            return;
        }

        await _bucketLock.WaitAsync(cancellationToken);
        try
        {
            if (!_bucketReady)
            {
                var buckets = await client.ListBucketsAsync(cancellationToken);
                if (buckets.Buckets?.Any(b => b.BucketName == _options.Bucket) != true)
                {
                    await client.PutBucketAsync(new PutBucketRequest { BucketName = _options.Bucket }, cancellationToken);
                }

                _bucketReady = true;
            }
        }
        finally
        {
            _bucketLock.Release();
        }
    }
}

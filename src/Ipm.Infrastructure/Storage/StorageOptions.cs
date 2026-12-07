namespace Ipm.Infrastructure.Storage;

/// <summary>Settings of the object store (section <c>Storage</c>): SeaweedFS, MinIO or any S3 compatible endpoint.</summary>
internal sealed class StorageOptions
{
    public const string Section = "Storage";

    /// <summary>For example <c>http://minio:9000</c>. Empty means no store is configured: file operations answer 503.</summary>
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>The address a user's browser reaches the store at; it is part of the signed download links (spec 13 R10). Empty: same as <see cref="Endpoint"/>.</summary>
    public string PublicEndpoint { get; set; } = string.Empty;

    /// <summary>Spec 13 R7: the largest file the department structure accepts, in megabytes.</summary>
    public int MaxFileMb { get; set; } = 200;

    public string AccessKey { get; set; } = string.Empty;

    public string SecretKey { get; set; } = string.Empty;

    public string Bucket { get; set; } = "ipm";

    public string Region { get; set; } = "us-east-1";

    public bool IsConfigured => Endpoint.Length > 0 && AccessKey.Length > 0 && SecretKey.Length > 0;
}

namespace Ipm.Application.Abstractions.Storage;

/// <summary>A temporary address the browser fetches an object from, straight from the store.</summary>
public sealed record DownloadLink(Uri Url, DateTimeOffset ExpiresAt);

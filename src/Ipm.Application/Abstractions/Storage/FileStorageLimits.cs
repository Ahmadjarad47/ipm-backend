namespace Ipm.Application.Abstractions.Storage;

/// <summary>What the configured store accepts (spec 13 R7). Bound from the storage settings, so one place holds it.</summary>
public sealed record FileStorageLimits(int MaxFileMb)
{
    public const int DefaultMaxFileMb = 200;

    public long MaxFileBytes => MaxFileMb * 1024L * 1024L;
}

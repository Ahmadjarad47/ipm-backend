using Ipm.Domain.Common;

namespace Ipm.Domain.Files;

/// <summary>Errors of the file store itself (spec 05d R13), shared by every part that keeps file bytes.</summary>
public static class FileErrors
{
    public static readonly Error NotFound = Error.NotFound("File.NotFound", "الملف غير موجود.");

    /// <summary>R13: the store did not answer, or is not configured. Nothing was saved.</summary>
    public static readonly Error StorageUnavailable = Error.Unavailable("File.StorageUnavailable", "مخزن الملفات غير متاح حالياً، حاول لاحقاً.");
}

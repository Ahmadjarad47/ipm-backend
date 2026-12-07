namespace Ipm.Application.Features.Organization.DepartmentStructure.Common;

/// <summary>
/// A file of an upload, as the API hands it over without HTTP types: its name and type as the client sent them, its length, and a way to read
/// it (more than once: the hash first, then the store, and again if a transient database failure runs the work twice).
/// </summary>
public sealed record UploadedFileContent(string FileName, string? ContentType, long Length, Func<Stream> Open);

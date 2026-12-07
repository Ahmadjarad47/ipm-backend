namespace Ipm.Application.Features.Work.Comments.Common;

/// <summary>One file of a request, as the application sees it: the name the client gave, its size, and a way to read its bytes (any number of times).</summary>
public sealed record FileUpload(string FileName, long Length, Func<Stream> OpenRead);

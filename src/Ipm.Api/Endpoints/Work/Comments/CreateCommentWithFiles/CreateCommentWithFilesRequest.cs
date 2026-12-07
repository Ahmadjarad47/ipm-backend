namespace Ipm.Api.Endpoints.Work.Comments.CreateCommentWithFiles;

/// <summary>
/// The multipart fields of the request. Only describes the body in the OpenAPI document: the endpoint reads the form itself, so the size limits
/// can follow the settings of the moment (05d §5).
/// </summary>
/// <param name="SubjectType"><c>project</c> or <c>work-item</c>.</param>
/// <param name="SubjectId">The project or the work item.</param>
/// <param name="Body">Optional (up to 5000 characters) when there are files.</param>
/// <param name="Files">One to five files (field name <c>files</c>, repeated).</param>
public sealed record CreateCommentWithFilesRequest(string SubjectType, Guid SubjectId, string? Body, IFormFileCollection Files);

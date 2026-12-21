namespace Ipm.Api.Endpoints.Projects.Documents.UploadDocumentAttachments;

/// <summary>Only describes the multipart body in the OpenAPI document: the endpoint reads the form itself (limits from the settings).</summary>
/// <param name="Files">One to ten files (field name <c>files</c>, repeated).</param>
public sealed record UploadDocumentAttachmentsRequest(IFormFileCollection Files);

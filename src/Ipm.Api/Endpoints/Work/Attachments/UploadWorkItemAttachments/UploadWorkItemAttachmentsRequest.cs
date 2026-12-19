namespace Ipm.Api.Endpoints.Work.Attachments.UploadWorkItemAttachments;

/// <summary>Only describes the multipart body in the OpenAPI document: the endpoint reads the form itself (limits from the settings).</summary>
/// <param name="Files">One to ten files (field name <c>files</c>, repeated).</param>
/// <param name="Description">Optional, up to 500 characters, kept on every file of the request.</param>
public sealed record UploadWorkItemAttachmentsRequest(IFormFileCollection Files, string? Description);

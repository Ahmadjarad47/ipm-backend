using Ipm.Application.Abstractions.Messaging;

namespace Ipm.Application.Features.Work.WorkItemAttachments.Commands.DeleteWorkItemAttachment;

/// <summary>Spec 14 R9: hides the file (soft delete). files.delete, or the uploader who still has files.upload.</summary>
public sealed record DeleteWorkItemAttachmentCommand(Guid WorkItemId, Guid Id) : ICommand;

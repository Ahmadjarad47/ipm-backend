using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.WorkItemAttachments.Common;

namespace Ipm.Application.Features.Work.WorkItemAttachments.Queries.GetWorkItemAttachments;

public sealed record GetWorkItemAttachmentsQuery(Guid WorkItemId) : IQuery<IReadOnlyList<WorkItemAttachmentResponse>>;

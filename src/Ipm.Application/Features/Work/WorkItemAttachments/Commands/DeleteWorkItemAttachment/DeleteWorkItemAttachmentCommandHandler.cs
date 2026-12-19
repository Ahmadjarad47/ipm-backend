using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.WorkItems.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.WorkItemAttachments.Commands.DeleteWorkItemAttachment;

internal sealed class DeleteWorkItemAttachmentCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog, TimeProvider time)
    : ICommandHandler<DeleteWorkItemAttachmentCommand>
{
    public async ValueTask<Result> Handle(DeleteWorkItemAttachmentCommand command, CancellationToken cancellationToken)
    {
        var guarded = await WorkItemGuard.ReadAsync(db, currentUser, access, securityLog, command.WorkItemId, Permissions.TasksView, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var (item, project, caller) = (guarded.Value.Item, guarded.Value.Project, guarded.Value.Caller);
        var attachment = await db.WorkItemAttachments.SingleOrDefaultAsync(a => a.Id == command.Id && a.WorkItemId == item.Id, cancellationToken);
        if (attachment is null || attachment.IsDeleted)
        {
            return WorkItemAttachmentErrors.NotFound;
        }

        var own = attachment.UploadedBy == caller.UserId && caller.Can(Permissions.FilesUpload, project.Id);
        if (!own)
        {
            var delete = await WorkItemGuard.RequireAsync(caller, project.Id, Permissions.FilesDelete, securityLog, cancellationToken);
            if (delete.IsFailure)
            {
                return delete.Error;
            }
        }

        if (project.IsArchived)
        {
            return WorkItemErrors.ProjectArchived; // R9
        }

        attachment.Delete(caller.UserId, time.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

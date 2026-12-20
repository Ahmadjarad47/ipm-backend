using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Documents.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;

namespace Ipm.Application.Features.Projects.Documents.Commands.DeleteDocument;

internal sealed class DeleteDocumentCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog, TimeProvider time)
    : ICommandHandler<DeleteDocumentCommand>
{
    public async ValueTask<Result> Handle(DeleteDocumentCommand command, CancellationToken cancellationToken)
    {
        var loaded = await DocumentGuard.LoadAsync(db, currentUser, access, securityLog, command.Id, Permissions.DocumentsManage, track: true, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error;
        }

        var (document, guarded) = loaded.Value;
        if (!document.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var editable = guarded.Project.EnsureEditable();
        if (editable.IsFailure)
        {
            return editable.Error;
        }

        document.Delete(guarded.Caller.UserId, time.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

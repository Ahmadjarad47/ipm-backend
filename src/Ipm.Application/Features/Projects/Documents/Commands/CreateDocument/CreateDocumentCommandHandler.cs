using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Documents.Common;
using Ipm.Application.Features.Projects.Projects.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;

namespace Ipm.Application.Features.Projects.Documents.Commands.CreateDocument;

internal sealed class CreateDocumentCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<CreateDocumentCommand, DocumentResponse>
{
    public async ValueTask<Result<DocumentResponse>> Handle(CreateDocumentCommand command, CancellationToken cancellationToken)
    {
        var guarded = await ProjectGuard.ReadWithAsync(db, currentUser, access, securityLog, command.ProjectId, Permissions.DocumentsManage, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var (project, caller) = (guarded.Value.Project, guarded.Value.Caller);
        var editable = project.EnsureEditable();
        if (editable.IsFailure)
        {
            return editable.Error;
        }

        var type = await DocumentGuard.ChooseTypeAsync(db, command.TypeId, null, cancellationToken); // R6
        if (type.IsFailure)
        {
            return type.Error;
        }

        var created = Document.Create(project.Id, type.Value, command.Title, command.Body, caller.UserId);
        if (created.IsFailure)
        {
            return created.Error;
        }

        db.Documents.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await DocumentReader.DetailAsync(db, created.Value.Id, cancellationToken);
    }
}

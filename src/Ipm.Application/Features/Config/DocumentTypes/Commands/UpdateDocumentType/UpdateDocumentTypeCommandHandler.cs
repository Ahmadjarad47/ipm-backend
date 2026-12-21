using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.DocumentTypes.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Config;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Config.DocumentTypes.Commands.UpdateDocumentType;

internal sealed class UpdateDocumentTypeCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateDocumentTypeCommand, DocumentTypeResponse>
{
    public async ValueTask<Result<DocumentTypeResponse>> Handle(UpdateDocumentTypeCommand command, CancellationToken cancellationToken)
    {
        var type = await db.DocumentTypes.SingleOrDefaultAsync(t => t.Id == command.Id, cancellationToken);
        if (type is null)
        {
            return DocumentTypeErrors.NotFound;
        }

        if (!type.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var check = DocumentType.Create(command.Name, command.SortOrder, command.Active, command.IsDefault); // R8, before anything is saved
        if (check.IsFailure)
        {
            return check.Error;
        }

        var normalized = DocumentType.Normalize(command.Name);
        if (await db.DocumentTypes.AnyAsync(t => t.Id != type.Id && t.NormalizedName == normalized, cancellationToken))
        {
            return DocumentTypeErrors.NameTaken; // R8
        }

        if (command.IsDefault)
        {
            foreach (var other in await db.DocumentTypes.Where(t => t.IsDefault && t.Id != type.Id).ToListAsync(cancellationToken))
            {
                other.ClearDefault(); // R8: one default
            }

            await unitOfWork.SaveChangesAsync(cancellationToken); // the old default is saved first (one default at any time)
        }

        var updated = type.Update(command.Name, command.SortOrder, command.Active, command.IsDefault);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DocumentTypeResponse.Of(type);
    }
}

using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.DocumentTypes.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Config;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Config.DocumentTypes.Commands.CreateDocumentType;

internal sealed class CreateDocumentTypeCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork)
    : ICommandHandler<CreateDocumentTypeCommand, DocumentTypeResponse>
{
    public async ValueTask<Result<DocumentTypeResponse>> Handle(CreateDocumentTypeCommand command, CancellationToken cancellationToken)
    {
        var created = DocumentType.Create(command.Name, command.SortOrder, command.Active, command.IsDefault);
        if (created.IsFailure)
        {
            return created.Error;
        }

        if (await db.DocumentTypes.AnyAsync(t => t.NormalizedName == created.Value.NormalizedName, cancellationToken))
        {
            return DocumentTypeErrors.NameTaken; // R8
        }

        if (command.IsDefault)
        {
            foreach (var other in await db.DocumentTypes.Where(t => t.IsDefault).ToListAsync(cancellationToken))
            {
                other.ClearDefault(); // R8: one default
            }

            await unitOfWork.SaveChangesAsync(cancellationToken); // the old default is saved first (one default at any time)
        }

        db.DocumentTypes.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DocumentTypeResponse.Of(created.Value);
    }
}

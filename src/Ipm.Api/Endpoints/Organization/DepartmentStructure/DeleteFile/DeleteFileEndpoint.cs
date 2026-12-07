using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Organization.DepartmentStructure.Commands.DeleteFile;
using Mediator;

namespace Ipm.Api.Endpoints.Organization.DepartmentStructure.DeleteFile;

internal sealed class DeleteFileEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("department-files/{fileId:guid}", async (Guid fileId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new DeleteFileCommand(fileId), ct)).ToHttpResult())
            .WithTags(OrganizationTags.Structure)
            .WithSummary("حذف ملف")
            .WithDescription("صاحب structure.manage يحذف أي ملف؛ والرافع نفسه (ومعه structure.upload وهو لسا عضو بالقسم) بيحذف ملفه، غيرهم 403. حذف ناعم والكائن بيضل بمخزن الملفات. القسم المعطّل ← 409.");
}

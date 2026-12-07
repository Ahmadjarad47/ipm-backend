using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Organization.DepartmentStructure.Commands.DeleteFolder;
using Ipm.Domain.Identity;
using Mediator;

namespace Ipm.Api.Endpoints.Organization.DepartmentStructure.DeleteFolder;

internal sealed class DeleteFolderEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("department-folders/{folderId:guid}", async (Guid folderId, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new DeleteFolderCommand(folderId, version), ct)).ToHttpResult();
            })
            .RequireAuthorization(Permissions.StructureManage)
            .WithTags(OrganizationTags.Structure)
            .WithSummary("حذف فولدر وكل اللي تحته (If-Match)")
            .WithDescription("بصلاحية structure.manage. حذف ناعم للفولدر وفولداراته وملفاته بمعاملة وحدة، والملفات بتضل بمخزن الملفات. الرد: folders وfiles (العدد المحذوف).");
}

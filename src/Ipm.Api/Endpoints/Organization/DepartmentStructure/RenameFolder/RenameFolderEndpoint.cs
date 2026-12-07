using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Organization.DepartmentStructure.Commands.RenameFolder;
using Ipm.Domain.Identity;
using Mediator;

namespace Ipm.Api.Endpoints.Organization.DepartmentStructure.RenameFolder;

internal sealed class RenameFolderEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("department-folders/{folderId:guid}", async (Guid folderId, RenameFolderRequest r, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new RenameFolderCommand(folderId, r.Name ?? string.Empty, version), ct)).ToETagResult(http.Response, f => f.Version);
            })
            .RequireAuthorization(Permissions.StructureManage)
            .WithTags(OrganizationTags.Structure)
            .WithSummary("إعادة تسمية فولدر (If-Match)")
            .WithDescription("بصلاحية structure.manage. نفس قواعد الاسم عند الإضافة (400 InvalidName، 409 NameTaken). ما في نقل: الأب ما بيتغيّر.");
}

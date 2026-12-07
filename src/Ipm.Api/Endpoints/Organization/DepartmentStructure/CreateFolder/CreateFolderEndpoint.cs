using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Organization.DepartmentStructure.Commands.CreateFolder;
using Ipm.Domain.Identity;
using Mediator;

namespace Ipm.Api.Endpoints.Organization.DepartmentStructure.CreateFolder;

internal sealed class CreateFolderEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("departments/{id:guid}/folders", async (Guid id, CreateFolderRequest r, ISender sender, HttpResponse response, CancellationToken ct) =>
                (await sender.Send(new CreateFolderCommand(id, r.ParentId, r.Name ?? string.Empty), ct))
                    .ToCreatedETagResult(response, f => f.Version, f => $"/api/v1/departments/{id}/folders"))
            .RequireAuthorization(Permissions.StructureManage)
            .WithTags(OrganizationTags.Structure)
            .WithSummary("إضافة فولدر")
            .WithDescription("بصلاحية structure.manage. الاسم من 1 إلى 120 حرفاً بدون / أو \\ (400 DepartmentFolder.InvalidName)، فريد بين الإخوة بدون حساسية للحالة (409 DepartmentFolder.NameTaken). الأب من نفس القسم وغير محذوف (404 DepartmentFolder.NotFound) والعمق الأقصى 10 (400 DepartmentFolder.TooDeep). القسم المعطّل ← 409 Department.Inactive.");
}

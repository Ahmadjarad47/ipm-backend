using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Organization.DepartmentStructure.Commands.ImportFolders;
using Ipm.Domain.Identity;
using Ipm.Domain.Organization;
using Mediator;
using Microsoft.AspNetCore.Mvc;

namespace Ipm.Api.Endpoints.Organization.DepartmentStructure.ImportFolders;

internal sealed class ImportFoldersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("departments/{id:guid}/folders/import", async (
                    Guid id, IFormFile? file, [FromForm] Guid? parentId, ISender sender, CancellationToken ct) =>
            {
                if (file is null)
                {
                    return DepartmentFolderErrors.ImportInvalid("لم يُرسل ملف zip في الحقل file").ToProblem();
                }

                return (await sender.Send(new ImportFoldersCommand(id, parentId, file.Length, file.OpenReadStream), ct)).ToHttpResult();
            })
            // The API signs in with a bearer token, so there is no cookie session for a forged form to ride on.
            .DisableAntiforgery()
            .RequireAuthorization(Permissions.StructureManage)
            .WithTags(OrganizationTags.Structure)
            .WithSummary("استيراد شجرة فولدرات من zip")
            .WithDescription("بصلاحية structure.manage. multipart/form-data: file (zip، حتى 10 MB) وparentId اختياري (فاضي = الجذر). بيقرأ أسماء الفولدرات بس من فهرس الملف؛ الملفات اللي جوّا بتنتجاهل. الفولدرات بتندمج مع الموجود بنفس الاسم. اسم غلط أو أكثر من 500 فولدر ← 400 DepartmentFolder.ImportInvalid وما بينضاف شي. الرد: created وexisting.");
}

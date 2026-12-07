using Ipm.Api.Infrastructure;
using Ipm.Application.Abstractions.Storage;
using Ipm.Application.Features.Organization.DepartmentStructure.Commands.UploadFiles;
using Ipm.Application.Features.Organization.DepartmentStructure.Common;
using Ipm.Domain.Organization;
using Mediator;
using Microsoft.AspNetCore.Mvc;

namespace Ipm.Api.Endpoints.Organization.DepartmentStructure.UploadFiles;

internal sealed class UploadFilesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        // R7: the request may carry ten files of the largest size; this is the only route with a raised limit (with the zip import, below the default).
        var limits = app.ServiceProvider.GetRequiredService<FileStorageLimits>();

        app.MapPost("department-folders/{folderId:guid}/files", async (Guid folderId, IFormFileCollection files, ISender sender, CancellationToken ct) =>
                {
                    var contents = files.GetFiles("files")
                        .Select(f => new UploadedFileContent(f.FileName, f.ContentType, f.Length, f.OpenReadStream))
                        .ToList();
                    return (await sender.Send(new UploadFilesCommand(folderId, contents), ct))
                        .ToCreatedResult(_ => $"/api/v1/department-folders/{folderId}/files");
                })
            // The API signs in with a bearer token, so there is no cookie session for a forged form to ride on.
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(limits.MaxFileBytes * DepartmentFile.MaxFilesPerUpload + (1024 * 1024)))
            .WithTags(OrganizationTags.Structure)
            .WithSummary("رفع ملفات لفولدر")
            .WithDescription("structure.upload لفولدرات قسمك الحالي، أو structure.manage لأي قسم بتقدر تشوفه (غيره 403). multipart/form-data: files (من 1 إلى 10 ملفات، كل واحد أكبر من 0 وحتى FileStorage MaxFileMb). كل الامتدادات مسموحة والتنزيل دائماً كمرفق. يا كل الملفات يا ولا واحد. الاسم المكرّر مسموح. القسم المعطّل ← 409.");
    }
}

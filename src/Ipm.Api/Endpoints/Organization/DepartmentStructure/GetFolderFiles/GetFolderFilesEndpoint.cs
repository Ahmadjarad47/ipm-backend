using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Organization.DepartmentStructure.Queries.GetFolderFiles;
using Mediator;

namespace Ipm.Api.Endpoints.Organization.DepartmentStructure.GetFolderFiles;

internal sealed class GetFolderFilesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("department-folders/{folderId:guid}/files", async (Guid folderId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetFolderFilesQuery(folderId), ct)).ToHttpResult())
            .WithTags(OrganizationTags.Structure)
            .WithSummary("ملفات فولدر (الأحدث أولاً)")
            .WithDescription("بقاعدة عرض القسم. id وfileName وsize (بايت) وcontentType وuploadedBy وuploadedByName وcreatedAt.");
}

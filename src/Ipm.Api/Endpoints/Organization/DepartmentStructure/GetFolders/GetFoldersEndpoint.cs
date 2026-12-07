using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Organization.DepartmentStructure.Queries.GetFolders;
using Mediator;

namespace Ipm.Api.Endpoints.Organization.DepartmentStructure.GetFolders;

internal sealed class GetFoldersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("departments/{id:guid}/folders", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetFoldersQuery(id), ct)).ToHttpResult())
            .WithTags(OrganizationTags.Structure)
            .WithSummary("فولدرات هيكلية القسم (مسطّحة)")
            .WithDescription("بقاعدة عرض القسم (departments.view_all، أو departments.view وأنت عضو بالقسم). كل الفولدرات غير المحذوفة مرتّبة بالاسم: id وparentId وname وfileCount (ملفات الفولدر نفسه فقط) وversion. الواجهة بتبني الشجرة.");
}

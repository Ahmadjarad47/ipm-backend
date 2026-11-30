using Ipm.Api.Infrastructure;
using Ipm.Application.Common.Pagination;
using Ipm.Application.Features.Organization.Departments.Common;
using Ipm.Application.Features.Organization.Departments.Queries.GetDepartmentArchive;
using Mediator;

namespace Ipm.Api.Endpoints.Organization.Departments.GetDepartmentArchive;

internal sealed class GetDepartmentArchiveEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("departments/{id:guid}/archive", async (
                    Guid id,
                    ISender sender,
                    CancellationToken ct,
                    Guid? projectId = null,
                    Guid? assigneeId = null,
                    string? statusCategory = null,
                    DateOnly? from = null,
                    DateOnly? to = null,
                    string? q = null,
                    bool includeArchived = true,
                    string? sort = null,
                    bool desc = false,
                    int page = 1,
                    int pageSize = 50) =>
                (await sender.Send(
                    new GetDepartmentArchiveQuery(
                        id, new DepartmentWorkFilter(projectId, assigneeId, statusCategory, from, to), q, includeArchived, sort, desc,
                        new PageRequest(page, pageSize)), ct))
                    .ToHttpResult())
            .WithTags(OrganizationTags.Departments)
            .WithSummary("أرشيف القسم: كل عمل انكلّف فيه موظف وهو بالقسم")
            .WithDescription("departments.view_all، أو departments.view لقسمك. الصفوف حسب صلاحيتك: tasks.view أو departments.tasks.view، وإلا مشاريعك فقط (مشروع مخفي ← فاضي). statusCategory قائمة بفواصل، وfrom وto يوم بتوقيت المؤسسة. q بالرمز أو العنوان. sort: createdAt وref وtitle وdueDate وcompletedAt وstatus (بدونه الأحدث إنشاءً أولاً). pageSize حتى 200.");
}

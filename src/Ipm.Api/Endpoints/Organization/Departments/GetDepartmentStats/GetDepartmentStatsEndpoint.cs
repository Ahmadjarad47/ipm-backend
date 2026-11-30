using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Organization.Departments.Common;
using Ipm.Application.Features.Organization.Departments.Queries.GetDepartmentStats;
using Mediator;

namespace Ipm.Api.Endpoints.Organization.Departments.GetDepartmentStats;

internal sealed class GetDepartmentStatsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("departments/{id:guid}/stats", async (
                    Guid id,
                    ISender sender,
                    CancellationToken ct,
                    Guid? projectId = null,
                    Guid? assigneeId = null,
                    string? statusCategory = null,
                    DateOnly? from = null,
                    DateOnly? to = null) =>
                (await sender.Send(
                    new GetDepartmentStatsQuery(id, new DepartmentWorkFilter(projectId, assigneeId, statusCategory, from, to)), ct))
                    .ToHttpResult())
            .WithTags(OrganizationTags.Departments)
            .WithSummary("لوحة القسم")
            .WithDescription("departments.view_all، أو departments.view لقسمك. الأعمال اللي إلها تكليف مفتوح بالقسم، غير المؤرشفة وبمشروع غير مؤرشف، وحسب صلاحيتك متل الأرشيف. pending = not-started، inProgress = active + blocked. statusCategory قائمة بفواصل، وfrom وto يوم بتوقيت المؤسسة.");
}

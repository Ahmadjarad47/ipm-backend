using Ipm.Api.Infrastructure;
using Ipm.Application.Common.Pagination;
using Ipm.Application.Features.Organization.Departments.Queries.GetDepartmentMembers;
using Mediator;

namespace Ipm.Api.Endpoints.Organization.Departments.GetDepartmentMembers;

internal sealed class GetDepartmentMembersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("departments/{id:guid}/members", async (
                    Guid id,
                    ISender sender,
                    CancellationToken ct,
                    bool includeFormer = false,
                    int page = 1,
                    int pageSize = 50) =>
                (await sender.Send(new GetDepartmentMembersQuery(id, includeFormer, new PageRequest(page, pageSize)), ct)).ToHttpResult())
            .WithTags(OrganizationTags.Departments)
            .WithSummary("موظفو القسم")
            .WithDescription("departments.view_all، أو departments.view لقسمك الحالي. includeFormer=true بيضيف كل فترة انتهت (صف لكل فترة). pageSize حتى 200.");
}

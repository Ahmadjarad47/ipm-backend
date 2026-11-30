using Ipm.Api.Infrastructure;
using Ipm.Application.Common.Pagination;
using Ipm.Application.Features.Organization.Departments.Queries.GetDepartments;
using Mediator;

namespace Ipm.Api.Endpoints.Organization.Departments.GetDepartments;

internal sealed class GetDepartmentsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("departments", async (
                    ISender sender,
                    CancellationToken ct,
                    string? q = null,
                    bool? active = null,
                    int page = 1,
                    int pageSize = 50) =>
                (await sender.Send(new GetDepartmentsQuery(q, active, new PageRequest(page, pageSize)), ct)).ToHttpResult())
            .WithTags(OrganizationTags.Departments)
            .WithSummary("الأقسام مع عدد موظفيها النشطين")
            .WithDescription("departments.view_all أو departments.manage: كل الأقسام. departments.view لوحدها: قسمك فقط. q يبحث بالاسم. pageSize حتى 200.");
}

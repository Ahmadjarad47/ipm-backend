using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Organization.Departments.Queries.GetDepartmentLookup;
using Mediator;

namespace Ipm.Api.Endpoints.Organization.Departments.GetDepartmentLookup;

internal sealed class GetDepartmentLookupEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("departments/lookup", async (ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetDepartmentLookupQuery(), ct)).ToHttpResult())
            .WithTags(OrganizationTags.Departments)
            .WithSummary("كل الأقسام باختصار (للقوائم)")
            .WithDescription("لأي مستخدم مسجّل: المعرّف والاسم وهل القسم مفعّل أو افتراضي، مرتبة بالاسم.");
}

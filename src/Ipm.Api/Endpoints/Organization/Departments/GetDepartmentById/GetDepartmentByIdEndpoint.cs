using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Organization.Departments.Queries.GetDepartmentById;
using Mediator;

namespace Ipm.Api.Endpoints.Organization.Departments.GetDepartmentById;

internal sealed class GetDepartmentByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("departments/{id:guid}", async (Guid id, ISender sender, HttpResponse response, CancellationToken ct) =>
                (await sender.Send(new GetDepartmentByIdQuery(id), ct)).ToETagResult(response, d => d.Version))
            .WithTags(OrganizationTags.Departments)
            .WithSummary("قسم واحد (ETag)")
            .WithDescription("departments.view_all أو departments.manage، أو departments.view لقسمك الحالي. غير ذلك 403.");
}

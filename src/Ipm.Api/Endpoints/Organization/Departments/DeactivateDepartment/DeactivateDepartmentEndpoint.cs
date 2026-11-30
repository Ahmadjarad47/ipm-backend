using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Organization.Departments.Commands.DeactivateDepartment;
using Ipm.Domain.Identity;
using Mediator;

namespace Ipm.Api.Endpoints.Organization.Departments.DeactivateDepartment;

internal sealed class DeactivateDepartmentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("departments/{id:guid}/deactivate", async (Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new DeactivateDepartmentCommand(id, version), ct)).ToETagResult(http.Response, d => d.Version);
            })
            .RequireAuthorization(Permissions.DepartmentsManage)
            .WithTags(OrganizationTags.Departments)
            .WithSummary("تعطيل قسم (If-Match)")
            .WithDescription("ممنوع للقسم الافتراضي ولقسم فيه موظفين نشطين (409). القسم المعطّل ما بيقبل موظفين ولا تكليفات جديدة، وأرشيفه ولوحته بيضلوا مقروءين.");
}

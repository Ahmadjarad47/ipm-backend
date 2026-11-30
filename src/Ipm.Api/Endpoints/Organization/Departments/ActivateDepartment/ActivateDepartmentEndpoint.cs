using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Organization.Departments.Commands.ActivateDepartment;
using Ipm.Domain.Identity;
using Mediator;

namespace Ipm.Api.Endpoints.Organization.Departments.ActivateDepartment;

internal sealed class ActivateDepartmentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("departments/{id:guid}/activate", async (Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new ActivateDepartmentCommand(id, version), ct)).ToETagResult(http.Response, d => d.Version);
            })
            .RequireAuthorization(Permissions.DepartmentsManage)
            .WithTags(OrganizationTags.Departments)
            .WithSummary("تفعيل قسم (If-Match)")
            .WithDescription("القسم المفعّل بيقبل موظفين وتكليفات جديدة.");
}

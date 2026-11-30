using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Organization.Departments.Commands.UpdateDepartment;
using Ipm.Domain.Identity;
using Mediator;

namespace Ipm.Api.Endpoints.Organization.Departments.UpdateDepartment;

internal sealed class UpdateDepartmentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("departments/{id:guid}", async (Guid id, UpdateDepartmentRequest r, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new UpdateDepartmentCommand(id, r.Name, r.Description ?? string.Empty, version), ct))
                    .ToETagResult(http.Response, d => d.Version);
            })
            .RequireAuthorization(Permissions.DepartmentsManage)
            .WithTags(OrganizationTags.Departments)
            .WithSummary("تعديل قسم (If-Match)")
            .WithDescription("الاسم والوصف. الاسم فريد (409 Department.NameTaken).");
}

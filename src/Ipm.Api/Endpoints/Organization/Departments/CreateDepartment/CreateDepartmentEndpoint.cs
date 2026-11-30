using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Organization.Departments.Commands.CreateDepartment;
using Ipm.Domain.Identity;
using Mediator;

namespace Ipm.Api.Endpoints.Organization.Departments.CreateDepartment;

internal sealed class CreateDepartmentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("departments", async (CreateDepartmentRequest r, ISender sender, HttpResponse response, CancellationToken ct) =>
                (await sender.Send(new CreateDepartmentCommand(r.Name, r.Description ?? string.Empty), ct))
                    .ToCreatedETagResult(response, d => d.Version, d => $"/api/v1/departments/{d.Id}"))
            .RequireAuthorization(Permissions.DepartmentsManage)
            .WithTags(OrganizationTags.Departments)
            .WithSummary("إنشاء قسم")
            .WithDescription("الاسم فريد بدون حساسية لحالة الأحرف (409 Department.NameTaken).");
}

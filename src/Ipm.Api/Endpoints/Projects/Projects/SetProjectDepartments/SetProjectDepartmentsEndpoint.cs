using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Projects.Projects.Commands.SetProjectDepartments;
using Mediator;

namespace Ipm.Api.Endpoints.Projects.Projects.SetProjectDepartments;

internal sealed class SetProjectDepartmentsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("projects/{id:guid}/departments", async (Guid id, SetProjectDepartmentsRequest r, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new SetProjectDepartmentsCommand(id, r.Departments ?? [], version), ct)).ToETagResult(http.Response, p => p.Version);
            })
            .WithTags(ProjectsTags.Projects)
            .WithSummary("الأقسام الأعضاء بالمشروع (If-Match)")
            .WithDescription("بصلاحية projects.members.manage. القائمة كاملة { departmentId, roleId }. موظفو القسم النشطون بيصيروا أعضاء بالدور (عن طريق القسم)، وفك القسم بيشيل اللي انضافوا عن طريقه بس.");
}

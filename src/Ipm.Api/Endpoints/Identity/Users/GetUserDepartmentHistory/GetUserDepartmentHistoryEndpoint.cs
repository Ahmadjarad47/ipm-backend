using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Identity.Users.Queries.GetUserDepartmentHistory;
using Ipm.Domain.Identity;
using Mediator;

namespace Ipm.Api.Endpoints.Identity.Users.GetUserDepartmentHistory;

internal sealed class GetUserDepartmentHistoryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("users/{id:guid}/department-history", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetUserDepartmentHistoryQuery(id), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.PermissionsAssign)
            .WithTags(IdentityTags.Users)
            .WithSummary("سجل أقسام مستخدم (الأحدث أولاً)")
            .WithDescription("كل فترة بقسمها: من، إلى (فاضي للحالية)، ومين فتحها.");
}

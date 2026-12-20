using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Config.TimeActivities.Commands.UpdateTimeActivity;
using Ipm.Domain.Identity;
using Mediator;

namespace Ipm.Api.Endpoints.Config.TimeActivities.UpdateTimeActivity;

internal sealed class UpdateTimeActivityEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("time-activities/{id:guid}", async (Guid id, TimeActivityRequest r, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new UpdateTimeActivityCommand(id, r.Name, r.SortOrder ?? 0, r.Active ?? true, r.IsDefault ?? false, version), ct))
                    .ToETagResult(http.Response, a => a.Version);
            })
            .RequireAuthorization(Permissions.SettingsManage)
            .WithTags(ConfigTags.TimeActivities)
            .WithSummary("تعديل نوع نشاط (If-Match)")
            .WithDescription("بصلاحية settings.manage. ما بينحذف، بيتعطّل.");
}

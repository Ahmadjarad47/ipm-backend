using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.TimeEntries.Commands.UpdateTimeEntry;
using Mediator;

namespace Ipm.Api.Endpoints.Work.TimeEntries.UpdateTimeEntry;

internal sealed class UpdateTimeEntryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("time-entries/{id:guid}", async (Guid id, TimeEntryRequest r, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new UpdateTimeEntryCommand(id, r.SpentOn, r.Hours, r.ActivityId, r.Comment, version, r.UserId), ct))
                    .ToETagResult(http.Response, e => e.Version);
            })
            .WithTags(WorkTags.Time)
            .WithSummary("تعديل سجل وقت (If-Match)")
            .WithDescription("صاحبه مع time.log، أو time.manage. تغيير الشخص بيحتاج time.manage والشخص عضو بالمشروع.");
}

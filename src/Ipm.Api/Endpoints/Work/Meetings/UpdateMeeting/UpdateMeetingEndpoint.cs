using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.Meetings.Commands.UpdateMeeting;
using Mediator;

namespace Ipm.Api.Endpoints.Work.Meetings.UpdateMeeting;

internal sealed class UpdateMeetingEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("meetings/{id:guid}", async (Guid id, MeetingRequest r, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new UpdateMeetingCommand(id, r.Title, r.Location, r.StartsAt, r.DurationMinutes, version), ct))
                    .ToETagResult(http.Response, m => m.Version);
            })
            .WithTags(WorkTags.Meetings)
            .WithSummary("تعديل اجتماع (If-Match)")
            .WithDescription("بصلاحية meetings.manage. الاجتماع المغلق ما بيتعدّل (422 Meeting.Closed).");
}

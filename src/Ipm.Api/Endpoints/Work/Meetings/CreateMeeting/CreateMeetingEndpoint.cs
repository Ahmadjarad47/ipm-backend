using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.Meetings.Commands.CreateMeeting;
using Mediator;

namespace Ipm.Api.Endpoints.Work.Meetings.CreateMeeting;

internal sealed class CreateMeetingEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("projects/{id:guid}/meetings", async (Guid id, MeetingRequest r, ISender sender, HttpResponse response, CancellationToken ct) =>
                (await sender.Send(new CreateMeetingCommand(id, r.Title, r.Location, r.StartsAt, r.DurationMinutes, r.ParticipantIds), ct))
                    .ToCreatedETagResult(response, m => m.Version, m => $"/api/v1/meetings/{m.Id}"))
            .WithTags(WorkTags.Meetings)
            .WithSummary("إنشاء اجتماع")
            .WithDescription(
                "بصلاحية meetings.manage والمشروع غير مؤرشف. العنوان مطلوب حتى 200، والمدة 1–1440 دقيقة (400 Meeting.Invalid). "
                + "participantIds أعضاء بالمشروع بدون تكرار (422 Meeting.ParticipantsInvalid)، وكل واحد بيوصله إشعار meeting.invited.");
}

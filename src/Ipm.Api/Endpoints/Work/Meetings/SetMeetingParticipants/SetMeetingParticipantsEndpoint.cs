using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.Meetings.Commands.SetMeetingParticipants;
using Mediator;

namespace Ipm.Api.Endpoints.Work.Meetings.SetMeetingParticipants;

internal sealed class SetMeetingParticipantsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("meetings/{id:guid}/participants", async (Guid id, MeetingParticipantsRequest r, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new SetMeetingParticipantsCommand(id, r.Participants ?? [], version), ct)).ToETagResult(http.Response, m => m.Version);
            })
            .WithTags(WorkTags.Meetings)
            .WithSummary("المدعوون والحضور (If-Match)")
            .WithDescription(
                "القائمة كاملة: [{ userId, invited, attended? }]. بصلاحية meetings.manage. الجدد أعضاء بالمشروع بدون تكرار (422 Meeting.ParticipantsInvalid)، "
                + "والمدعو الجديد بيوصله meeting.invited. الاجتماع المغلق بياخد الحضور بس (422 Meeting.Closed).");
}

using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.Meetings.Commands.ReopenMeeting;
using Mediator;

namespace Ipm.Api.Endpoints.Work.Meetings.ReopenMeeting;

internal sealed class ReopenMeetingEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("meetings/{id:guid}/reopen", async (Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new ReopenMeetingCommand(id, version), ct)).ToETagResult(http.Response, m => m.Version);
            })
            .WithTags(WorkTags.Meetings)
            .WithSummary("إعادة فتح اجتماع (If-Match)")
            .WithDescription("بصلاحية meetings.manage.");
}

using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.Meetings.Commands.DeleteMeeting;
using Mediator;

namespace Ipm.Api.Endpoints.Work.Meetings.DeleteMeeting;

internal sealed class DeleteMeetingEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("meetings/{id:guid}", async (Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new DeleteMeetingCommand(id, version), ct)).ToHttpResult();
            })
            .WithTags(WorkTags.Meetings)
            .WithSummary("حذف اجتماع (If-Match)")
            .WithDescription("بصلاحية meetings.manage. بينحذف مع مدعويه وجدول أعماله، والتدقيق بيحفظ الأثر.");
}

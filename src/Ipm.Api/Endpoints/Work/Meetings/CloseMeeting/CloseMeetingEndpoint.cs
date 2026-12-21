using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.Meetings.Commands.CloseMeeting;
using Mediator;

namespace Ipm.Api.Endpoints.Work.Meetings.CloseMeeting;

internal sealed class CloseMeetingEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("meetings/{id:guid}/close", async (Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new CloseMeetingCommand(id, version), ct)).ToETagResult(http.Response, m => m.Version);
            })
            .WithTags(WorkTags.Meetings)
            .WithSummary("إغلاق اجتماع (If-Match)")
            .WithDescription("بصلاحية meetings.manage. بعد الإغلاق ما بيتغيّر إلا نتيجة البنود والحضور.");
}

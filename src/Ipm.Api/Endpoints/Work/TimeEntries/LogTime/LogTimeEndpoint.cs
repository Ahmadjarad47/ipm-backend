using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.TimeEntries.Commands.LogTime;
using Mediator;

namespace Ipm.Api.Endpoints.Work.TimeEntries.LogTime;

internal sealed class LogTimeEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("work-items/{id:guid}/time-entries", async (Guid id, TimeEntryRequest r, ISender sender, HttpResponse response, CancellationToken ct) =>
                (await sender.Send(new LogTimeCommand(id, r.SpentOn, r.Hours, r.ActivityId, r.Comment, r.UserId), ct))
                    .ToCreatedETagResult(response, e => e.Version, e => $"/api/v1/work-items/{e.WorkItemId}/time-entries"))
            .WithTags(WorkTags.Time)
            .WithSummary("تسجيل وقت")
            .WithDescription("لنفسك بصلاحية time.log، ولعضو آخر بـ time.manage. الساعات 0–999، والتاريخ ما بعد اليوم.");
}

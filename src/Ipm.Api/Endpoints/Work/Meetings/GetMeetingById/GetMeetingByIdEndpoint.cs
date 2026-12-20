using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.Meetings.Queries.GetMeetingById;
using Mediator;

namespace Ipm.Api.Endpoints.Work.Meetings.GetMeetingById;

internal sealed class GetMeetingByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("meetings/{id:guid}", async (Guid id, ISender sender, HttpResponse response, CancellationToken ct) =>
                (await sender.Send(new GetMeetingByIdQuery(id), ct)).ToETagResult(response, m => m.Version))
            .WithTags(WorkTags.Meetings)
            .WithSummary("اجتماع مع المدعوين وجدول الأعمال (ETag)")
            .WithDescription("بصلاحية meetings.view بالمشروع أو إذا أنت مدعو، وإلا 404 Meeting.NotFound. جدول الأعمال بالترتيب.");
}

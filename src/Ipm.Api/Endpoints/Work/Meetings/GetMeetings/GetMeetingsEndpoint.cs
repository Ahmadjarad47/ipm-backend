using Ipm.Api.Infrastructure;
using Ipm.Application.Common.Pagination;
using Ipm.Application.Features.Work.Meetings.Queries.GetMeetings;
using Ipm.Domain.Work;
using Mediator;

namespace Ipm.Api.Endpoints.Work.Meetings.GetMeetings;

internal sealed class GetMeetingsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("meetings", async (
                    ISender sender, CancellationToken ct, Guid? projectId = null, string? state = null, DateOnly? from = null, DateOnly? to = null,
                    int page = 1, int pageSize = 50) =>
            {
                var parsed = KebabCaseEnum.ParseQuery<MeetingState>(state, "state", out var problem);
                if (problem is not null)
                {
                    return problem;
                }

                return (await sender.Send(new GetMeetingsQuery(projectId, parsed, from, to, new PageRequest(page, pageSize)), ct)).ToHttpResult();
            })
            .WithTags(WorkTags.Meetings)
            .WithSummary("الاجتماعات التي تراها")
            .WithDescription(
                "اجتماعات المشاريع اللي معك فيها meetings.view، والاجتماعات اللي أنت مدعو لها. state: open أو closed؛ from وto أيام (yyyy-MM-dd، شاملين) بتوقيت المؤسسة على موعد البداية. "
                + "الأقرب أولاً: القادمة من الأقرب، ثم الماضية من الأحدث. pageSize حتى 200.");
}

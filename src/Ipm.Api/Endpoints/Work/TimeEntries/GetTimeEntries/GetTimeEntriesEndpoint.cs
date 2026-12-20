using Ipm.Api.Infrastructure;
using Ipm.Application.Common.Pagination;
using Ipm.Application.Features.Work.TimeEntries.Queries.GetTimeEntries;
using Mediator;

namespace Ipm.Api.Endpoints.Work.TimeEntries.GetTimeEntries;

internal sealed class GetTimeEntriesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("time-entries", async (
                    ISender sender, CancellationToken ct, Guid? projectId = null, Guid? userId = null, Guid? workItemId = null, DateOnly? from = null,
                    DateOnly? to = null, int page = 1, int pageSize = 50) =>
                (await sender.Send(new GetTimeEntriesQuery(projectId, userId, workItemId, from, to, new PageRequest(page, pageSize)), ct)).ToHttpResult())
            .WithTags(WorkTags.Time)
            .WithSummary("سجلات الوقت مع المجموع")
            .WithDescription("بالمشاريع المرئية: سجلاتك دائماً، وسجلات الكل حيث معك time.view. totalHours لكل ما يطابق الفلتر.");
}

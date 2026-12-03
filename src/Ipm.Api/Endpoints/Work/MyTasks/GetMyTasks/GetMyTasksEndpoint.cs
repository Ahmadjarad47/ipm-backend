using Ipm.Api.Infrastructure;
using Ipm.Application.Common.Pagination;
using Ipm.Application.Features.Work.MyTasks.Queries.GetMyTasks;
using Mediator;

namespace Ipm.Api.Endpoints.Work.MyTasks.GetMyTasks;

internal sealed class GetMyTasksEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("me/tasks", async (
                    ISender sender,
                    CancellationToken ct,
                    string state = "open",
                    Guid? projectId = null,
                    string? priority = null,
                    string? q = null,
                    int page = 1,
                    int pageSize = 100) =>
                (await sender.Send(new GetMyTasksQuery(state, projectId, ListParameter.Words(priority), q, new PageRequest(page, pageSize)), ct)).ToHttpResult())
            .WithTags(WorkTags.WorkItems)
            .WithSummary("مهامي: الأعمال المسندة إليّ عبر كل المشاريع التي أراها")
            .WithDescription("state=open (الافتراضي) للمفتوح مرتباً بالاستحقاق (مع bucket: overdue وtoday وweek وlater وnone)، أو state=done للمنجز والملغى الأحدث أولاً. projectId وpriority (أكثر من قيمة بفواصل) وq بالرقم المرجعي أو العنوان. الرد: page (items وtotal وpage وpageSize) وsummary (open وoverdue وdueToday وdueThisWeek وdone وbyProject) بأرقام كل مهامي بدون ترقيم أو بحث أو فلاتر. المؤرشف مخفي. pageSize الافتراضي 100 وحتى 200.");
}

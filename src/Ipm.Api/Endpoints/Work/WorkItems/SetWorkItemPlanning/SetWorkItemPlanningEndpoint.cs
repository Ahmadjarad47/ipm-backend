using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.WorkItems.Commands.SetWorkItemPlanning;
using Ipm.Application.Features.Work.WorkItems.Common;
using Mediator;

namespace Ipm.Api.Endpoints.Work.WorkItems.SetWorkItemPlanning;

internal sealed class SetWorkItemPlanningEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("work-items/{id:guid}/planning", async (Guid id, SetWorkItemPlanningRequest r, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                var planning = new WorkItemPlanning(r.AccountableId, r.VersionId, r.EstimateHours, r.RemainingHours, r.ProgressPercent);
                return (await sender.Send(new SetWorkItemPlanningCommand(id, planning, version), ct)).ToETagResult(http.Response, i => i.Version);
            })
            .WithTags(WorkTags.WorkItems)
            .WithSummary("المسؤول والإصدار والساعات ونسبة الإنجاز (If-Match)")
            .WithDescription("القيم كاملة. تغيير المسؤول بيحتاج tasks.assign والباقي tasks.edit. المسؤول عضو نشط بالمشروع، والإصدار من نفس المشروع ومفتوح. "
                + "الساعات 0–99999 والمتبقي ≤ التقدير. إذا نسبة الإنجاز حسب الحالة (إعداد progressMode=status) ما بتنكتب يدوياً (422).");
}

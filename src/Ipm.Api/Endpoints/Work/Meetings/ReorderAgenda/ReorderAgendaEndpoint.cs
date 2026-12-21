using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.Meetings.Commands.ReorderAgenda;
using Mediator;

namespace Ipm.Api.Endpoints.Work.Meetings.ReorderAgenda;

internal sealed class ReorderAgendaEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("meetings/{id:guid}/agenda-items/order", async (Guid id, AgendaOrderRequest r, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new ReorderAgendaCommand(id, r.Ids ?? [], version), ct)).ToETagResult(http.Response, m => m.Version);
            })
            .WithTags(WorkTags.Meetings)
            .WithSummary("ترتيب جدول الأعمال (If-Match على الاجتماع)")
            .WithDescription("بصلاحية meetings.manage، والاجتماع مفتوح. ids: كل البنود بالترتيب الجديد، كل واحد مرة (422 Meeting.AgendaInvalid).");
}

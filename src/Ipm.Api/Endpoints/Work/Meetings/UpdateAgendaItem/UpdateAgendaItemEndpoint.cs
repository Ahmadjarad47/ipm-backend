using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.Meetings.Commands.UpdateAgendaItem;
using Ipm.Application.Features.Work.Meetings.Common;
using Mediator;

namespace Ipm.Api.Endpoints.Work.Meetings.UpdateAgendaItem;

internal sealed class UpdateAgendaItemEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("meetings/{id:guid}/agenda-items/{itemId:guid}", async (
                    Guid id, Guid itemId, AgendaItemRequest r, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                var item = new AgendaItemInput(r.Title, r.Notes, r.DurationMinutes, r.PresenterId, r.WorkItemId, r.InBacklog, r.Outcome);
                return (await sender.Send(new UpdateAgendaItemCommand(id, itemId, item, version), ct)).ToETagResult(http.Response, m => m.Version);
            })
            .WithTags(WorkTags.Meetings)
            .WithSummary("تعديل بند جدول الأعمال (If-Match على الاجتماع)")
            .WithDescription("بصلاحية meetings.manage. نفس حقول الإضافة مع outcome. بالاجتماع المغلق ما بيتغيّر إلا outcome (422 Meeting.Closed).");
}

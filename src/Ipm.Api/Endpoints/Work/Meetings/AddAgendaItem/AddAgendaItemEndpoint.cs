using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.Meetings.Commands.AddAgendaItem;
using Ipm.Application.Features.Work.Meetings.Common;
using Mediator;

namespace Ipm.Api.Endpoints.Work.Meetings.AddAgendaItem;

internal sealed class AddAgendaItemEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("meetings/{id:guid}/agenda-items", async (Guid id, AgendaItemRequest r, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                var item = new AgendaItemInput(r.Title, r.Notes, r.DurationMinutes, r.PresenterId, r.WorkItemId, r.InBacklog);
                return (await sender.Send(new AddAgendaItemCommand(id, item, version), ct)).ToETagResult(http.Response, m => m.Version);
            })
            .WithTags(WorkTags.Meetings)
            .WithSummary("إضافة بند لجدول الأعمال (If-Match على الاجتماع)")
            .WithDescription(
                "بصلاحية meetings.manage. البند إله عنوان أو عمل مربوط من نفس المشروع؛ والمقدّم مدعو أو عضو (422 Meeting.AgendaInvalid). "
                + "بينضاف بالآخر، وبيرجع الاجتماع كامل.");
}

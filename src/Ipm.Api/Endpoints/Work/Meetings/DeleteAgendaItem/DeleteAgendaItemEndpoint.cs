using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.Meetings.Commands.DeleteAgendaItem;
using Mediator;

namespace Ipm.Api.Endpoints.Work.Meetings.DeleteAgendaItem;

internal sealed class DeleteAgendaItemEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("meetings/{id:guid}/agenda-items/{itemId:guid}", async (Guid id, Guid itemId, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new DeleteAgendaItemCommand(id, itemId, version), ct)).ToETagResult(http.Response, m => m.Version);
            })
            .WithTags(WorkTags.Meetings)
            .WithSummary("حذف بند من جدول الأعمال (If-Match على الاجتماع)")
            .WithDescription("بصلاحية meetings.manage، والاجتماع مفتوح. بيرجع الاجتماع كامل.");
}

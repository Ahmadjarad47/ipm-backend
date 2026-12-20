using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.TimeEntries.Commands.DeleteTimeEntry;
using Mediator;

namespace Ipm.Api.Endpoints.Work.TimeEntries.DeleteTimeEntry;

internal sealed class DeleteTimeEntryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("time-entries/{id:guid}", async (Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new DeleteTimeEntryCommand(id, version), ct)).ToHttpResult();
            })
            .WithTags(WorkTags.Time)
            .WithSummary("حذف سجل وقت (If-Match)")
            .WithDescription("صاحبه مع time.log، أو time.manage. الحذف فعلي والتدقيق بيحفظ الأثر.");
}

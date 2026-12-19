using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.Watchers.Commands.SetWatchers;
using Mediator;

namespace Ipm.Api.Endpoints.Work.Watchers.SetWatchers;

internal sealed class SetWatchersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("work-items/{id:guid}/watchers", async (Guid id, SetWatchersRequest r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new SetWatchersCommand(id, r.UserIds ?? []), ct)).ToHttpResult())
            .WithTags(WorkTags.Watchers)
            .WithSummary("تعديل متابعي العمل")
            .WithDescription("بصلاحية tasks.edit. القائمة كاملة؛ كل متابع جديد مستخدم نشط بيقدر يشوف العمل (400 WorkItem.WatchersInvalid).");
}

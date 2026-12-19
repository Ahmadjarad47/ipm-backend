using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Config.ProjectFields.Queries.GetProjectFields;
using Mediator;

namespace Ipm.Api.Endpoints.Config.ProjectFields.GetProjectFields;

internal sealed class GetProjectFieldsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("project-fields", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetProjectFieldsQuery(), ct)).ToHttpResult())
            .WithTags(ConfigTags.ProjectFields)
            .WithSummary("أقسام حقول المشاريع وحقولها")
            .WithDescription("لأي مستخدم مسجّل (نموذج المشروع بيحتاجها). المعطّلة بترجع كمان وعليها active=false.");
}

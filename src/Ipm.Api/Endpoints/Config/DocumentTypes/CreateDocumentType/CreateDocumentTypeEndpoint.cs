using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Config.DocumentTypes.Commands.CreateDocumentType;
using Ipm.Domain.Identity;
using Mediator;

namespace Ipm.Api.Endpoints.Config.DocumentTypes.CreateDocumentType;

internal sealed class CreateDocumentTypeEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("document-types", async (DocumentTypeRequest r, ISender sender, HttpResponse response, CancellationToken ct) =>
                (await sender.Send(new CreateDocumentTypeCommand(r.Name, r.SortOrder ?? 0, r.Active ?? true, r.IsDefault ?? false), ct))
                    .ToCreatedETagResult(response, t => t.Version, _ => "/api/v1/document-types"))
            .RequireAuthorization(Permissions.SettingsManage)
            .WithTags(ConfigTags.DocumentTypes)
            .WithSummary("إنشاء نوع مستند")
            .WithDescription("بصلاحية settings.manage. الاسم فريد (409)، والافتراضي واحد ولازم يكون مفعّلاً (422).");
}

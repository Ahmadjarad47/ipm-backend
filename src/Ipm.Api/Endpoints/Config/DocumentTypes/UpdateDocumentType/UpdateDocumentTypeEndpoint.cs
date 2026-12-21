using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Config.DocumentTypes.Commands.UpdateDocumentType;
using Ipm.Domain.Identity;
using Mediator;

namespace Ipm.Api.Endpoints.Config.DocumentTypes.UpdateDocumentType;

internal sealed class UpdateDocumentTypeEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("document-types/{id:guid}", async (Guid id, DocumentTypeRequest r, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new UpdateDocumentTypeCommand(id, r.Name, r.SortOrder ?? 0, r.Active ?? true, r.IsDefault ?? false, version), ct))
                    .ToETagResult(http.Response, t => t.Version);
            })
            .RequireAuthorization(Permissions.SettingsManage)
            .WithTags(ConfigTags.DocumentTypes)
            .WithSummary("تعديل نوع مستند (If-Match)")
            .WithDescription("بصلاحية settings.manage. ما بينحذف، بيتعطّل. افتراضي جديد بيلغي القديم.");
}

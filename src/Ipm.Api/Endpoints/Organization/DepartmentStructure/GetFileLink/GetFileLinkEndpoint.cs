using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Organization.DepartmentStructure.Queries.GetFileLink;
using Mediator;

namespace Ipm.Api.Endpoints.Organization.DepartmentStructure.GetFileLink;

internal sealed class GetFileLinkEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("department-files/{fileId:guid}/link", async (Guid fileId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetFileLinkQuery(fileId), ct)).ToHttpResult())
            .WithTags(OrganizationTags.Structure)
            .WithSummary("رابط تنزيل مؤقت لملف")
            .WithDescription("بقاعدة عرض القسم. الرد: url (رابط موقّع من مخزن الملفات صالح 5 دقائق، بيحمّل الملف كمرفق بالاسم الأصلي) وexpiresAt. كل طلب رابط بيتسجّل بالتدقيق (departmentFile.downloaded). المخزن واقف ← 503 FileStorage.Unavailable.");
}

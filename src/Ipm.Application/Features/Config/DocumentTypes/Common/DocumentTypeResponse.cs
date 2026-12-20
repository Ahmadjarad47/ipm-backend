using Ipm.Domain.Config;

namespace Ipm.Application.Features.Config.DocumentTypes.Common;

/// <summary>Spec 16.2: one document type. <see cref="Version"/> is the ETag.</summary>
public sealed record DocumentTypeResponse(Guid Id, string Name, int SortOrder, bool Active, bool IsDefault, uint Version)
{
    public static DocumentTypeResponse Of(DocumentType t) => new(t.Id, t.Name, t.SortOrder, t.IsActive, t.IsDefault, t.Version);
}

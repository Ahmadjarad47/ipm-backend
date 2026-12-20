using Ipm.Domain.Config;

namespace Ipm.Application.Features.Config.ProjectFields.Common;

/// <summary>Spec 14.2: one project field definition. <see cref="Version"/> is sent as the ETag.</summary>
public sealed record ProjectFieldResponse(
    Guid Id,
    string Key,
    string Label,
    FieldType Type,
    bool Multiple,
    bool Required,
    Guid? SectionId,
    int SortOrder,
    IReadOnlyList<FieldOption> Options,
    string? Hint,
    decimal? Min,
    decimal? Max,
    bool Active,
    uint Version,
    Guid? GrantsRoleId = null);

using Ipm.Domain.Config;

namespace Ipm.Api.Endpoints.Config.ProjectFields;

/// <summary>
/// The body of create and update. On update <c>key</c> and <c>type</c> are only checked (a different value is refused). Spec 16 R11:
/// <c>grantsRoleId</c> (a user field only) is the project role everyone chosen in the field gets; on update a missing value clears it.
/// </summary>
public sealed record ProjectFieldRequest(
    string? Key,
    string Label,
    FieldType? Type,
    bool? Multiple,
    bool? Required,
    Guid? SectionId,
    int? SortOrder,
    IReadOnlyList<FieldOption>? Options,
    string? Hint,
    decimal? Min,
    decimal? Max,
    bool? Active,
    Guid? GrantsRoleId = null);

using Ipm.Domain.Config;

namespace Ipm.Api.Endpoints.Config.ProjectFields;

/// <summary>The body of create and update. On update <c>key</c> and <c>type</c> are only checked (a different value is refused).</summary>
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
    bool? Active);

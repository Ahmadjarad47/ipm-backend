using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.ProjectFields.Common;
using Ipm.Domain.Config;

namespace Ipm.Application.Features.Config.ProjectFields.Commands.UpdateProjectField;

/// <summary>Spec 14 R5: <paramref name="Key"/> and <paramref name="Type"/> are only checked (a different value is refused).</summary>
public sealed record UpdateProjectFieldCommand(
    Guid Id,
    string? Key,
    FieldType? Type,
    string Label,
    bool Multiple,
    bool Required,
    Guid? SectionId,
    int SortOrder,
    IReadOnlyList<FieldOption>? Options,
    string? Hint,
    decimal? Min,
    decimal? Max,
    bool Active,
    uint ExpectedVersion,
    Guid? GrantsRoleId = null) : ICommand<ProjectFieldResponse>;

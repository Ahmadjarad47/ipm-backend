using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.ProjectFields.Common;
using Ipm.Domain.Config;

namespace Ipm.Application.Features.Config.ProjectFields.Commands.CreateProjectField;

/// <summary>Spec 14 R5: a new project field. The key and the type never change afterwards.</summary>
public sealed record CreateProjectFieldCommand(
    string Key,
    string Label,
    FieldType Type,
    bool Multiple,
    bool Required,
    Guid? SectionId,
    int SortOrder,
    IReadOnlyList<FieldOption>? Options,
    string? Hint,
    decimal? Min,
    decimal? Max,
    bool Active,
    Guid? GrantsRoleId = null) : ICommand<ProjectFieldResponse>;

using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Projects.Common;
using Ipm.Domain.Projects;

namespace Ipm.Application.Features.Projects.Projects.Commands.SetProjectHealth;

/// <summary>Spec 14 R6: how the project is going and why. Null clears it.</summary>
public sealed record SetProjectHealthCommand(Guid Id, ProjectHealth? Health, string? Note, uint ExpectedVersion) : ICommand<ProjectResponse>;

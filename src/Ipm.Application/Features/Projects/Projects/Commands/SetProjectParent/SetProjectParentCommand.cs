using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Projects.Common;

namespace Ipm.Application.Features.Projects.Projects.Commands.SetProjectParent;

/// <summary>Spec 14 R1: makes the project a sub-project of <paramref name="ParentId"/>, or a top level one when it is null.</summary>
public sealed record SetProjectParentCommand(Guid Id, Guid? ParentId, uint ExpectedVersion) : ICommand<ProjectResponse>;

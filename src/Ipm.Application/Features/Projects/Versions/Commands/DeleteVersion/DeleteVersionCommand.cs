using Ipm.Application.Abstractions.Messaging;

namespace Ipm.Application.Features.Projects.Versions.Commands.DeleteVersion;

/// <summary>Spec 14 R16: only a version no work item points to (archived ones included) can be deleted.</summary>
public sealed record DeleteVersionCommand(Guid Id, uint ExpectedVersion) : ICommand;

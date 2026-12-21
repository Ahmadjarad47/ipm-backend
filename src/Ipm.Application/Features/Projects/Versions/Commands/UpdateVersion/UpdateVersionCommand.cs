using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Versions.Common;
using Ipm.Domain.Projects;

namespace Ipm.Application.Features.Projects.Versions.Commands.UpdateVersion;

public sealed record UpdateVersionCommand(
    Guid Id, string Name, string? Description, DateOnly? StartDate, DateOnly? DueDate, VersionStatus? Status, uint ExpectedVersion)
    : ICommand<VersionResponse>;

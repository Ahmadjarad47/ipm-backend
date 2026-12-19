using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Versions.Common;
using Ipm.Domain.Projects;

namespace Ipm.Application.Features.Projects.Versions.Commands.CreateVersion;

public sealed record CreateVersionCommand(
    Guid ProjectId, string Name, string? Description, DateOnly? StartDate, DateOnly? DueDate, VersionStatus? Status) : ICommand<VersionResponse>;

using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Versions.Common;

namespace Ipm.Application.Features.Projects.Versions.Queries.GetProjectVersions;

/// <summary>Spec 14.8: the versions of a project, by due date then name, with their progress.</summary>
public sealed record GetProjectVersionsQuery(Guid ProjectId) : IQuery<IReadOnlyList<VersionResponse>>;

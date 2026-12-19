using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Features.Projects.Projects.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Projects;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Projects.Versions.Common;

/// <summary>A version is guarded through its project (404 when the project is hidden, 403 without the permission).</summary>
internal static class VersionGuard
{
    public static async Task<Result<(ProjectVersion Version, Project Project)>> ChangeAsync(
        IApplicationDbContext db, IUserContext user, IAccessService access, ISecurityEventLog securityLog, Guid versionId, string permission,
        CancellationToken cancellationToken)
    {
        var version = await db.ProjectVersions.SingleOrDefaultAsync(v => v.Id == versionId, cancellationToken);
        if (version is null)
        {
            return ProjectVersionErrors.NotFound;
        }

        var project = await ProjectGuard.ReadWithAsync(db, user, access, securityLog, version.ProjectId, permission, cancellationToken);
        if (project.IsFailure)
        {
            return project.Error == ProjectErrors.NotFound ? ProjectVersionErrors.NotFound : project.Error;
        }

        return (version, project.Value.Project);
    }
}

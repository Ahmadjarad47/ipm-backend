using Ipm.Application.Abstractions.Data;
using Ipm.Domain.Config;
using Ipm.Domain.Projects;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Projects.Versions.Common;

/// <summary>Spec 14 R18: how many active work items each version has and how many of them are done.</summary>
internal static class VersionProgress
{
    public static async Task<Dictionary<Guid, (int Total, int Done)>> LoadAsync(
        IApplicationDbContext db, IReadOnlyCollection<Guid> versionIds, CancellationToken cancellationToken)
    {
        var rows = await db.WorkItems.AsNoTracking()
            .Where(i => i.VersionId != null && versionIds.Contains(i.VersionId.Value) && !i.IsArchived)
            .Join(db.Statuses.AsNoTracking(), i => i.StatusId, s => s.Id, (i, s) => new { VersionId = i.VersionId!.Value, s.Category })
            .GroupBy(r => r.VersionId)
            .Select(g => new { g.Key, Total = g.Count(), Done = g.Count(r => r.Category == StatusCategory.Done) })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(r => r.Key, r => (r.Total, r.Done));
    }

    public static VersionResponse ToResponse(this ProjectVersion version, IReadOnlyDictionary<Guid, (int Total, int Done)> progress)
    {
        var (total, done) = progress.GetValueOrDefault(version.Id);
        int? percent = total == 0 ? null : (int)Math.Round(done * 100m / total, MidpointRounding.AwayFromZero);
        return new VersionResponse(
            version.Id, version.ProjectId, version.Name, version.Description, version.StartDate, version.DueDate, version.Status,
            total, done, percent, version.Version);
    }
}

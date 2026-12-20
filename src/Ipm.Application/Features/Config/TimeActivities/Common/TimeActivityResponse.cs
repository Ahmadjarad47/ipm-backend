using Ipm.Domain.Config;

namespace Ipm.Application.Features.Config.TimeActivities.Common;

/// <summary>Spec 15.1: one activity. <see cref="Version"/> is the ETag.</summary>
public sealed record TimeActivityResponse(Guid Id, string Name, int SortOrder, bool Active, bool IsDefault, uint Version)
{
    public static TimeActivityResponse Of(TimeActivity a) => new(a.Id, a.Name, a.SortOrder, a.IsActive, a.IsDefault, a.Version);
}

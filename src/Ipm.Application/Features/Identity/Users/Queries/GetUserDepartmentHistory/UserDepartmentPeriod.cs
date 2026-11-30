namespace Ipm.Application.Features.Identity.Users.Queries.GetUserDepartmentHistory;

/// <summary>
/// One period in a department. <see cref="To"/> is null for the current one; <see cref="ChangedBy"/> is who opened it (null for the seed and
/// the migration).
/// </summary>
public sealed record UserDepartmentPeriod(Guid DepartmentId, string DepartmentName, DateTimeOffset From, DateTimeOffset? To, Guid? ChangedBy);

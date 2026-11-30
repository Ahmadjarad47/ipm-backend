using Ipm.Application.Abstractions.Messaging;

namespace Ipm.Application.Features.Identity.Users.Queries.GetUserDepartmentHistory;

/// <summary>Every department the user has belonged to, newest first (spec 12 R5).</summary>
public sealed record GetUserDepartmentHistoryQuery(Guid Id) : IQuery<IReadOnlyList<UserDepartmentPeriod>>;

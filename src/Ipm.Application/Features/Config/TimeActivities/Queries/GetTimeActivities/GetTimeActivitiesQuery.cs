using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.TimeActivities.Common;

namespace Ipm.Application.Features.Config.TimeActivities.Queries.GetTimeActivities;

public sealed record GetTimeActivitiesQuery : IQuery<IReadOnlyList<TimeActivityResponse>>;

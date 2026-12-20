using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.TimeActivities.Common;

namespace Ipm.Application.Features.Config.TimeActivities.Commands.CreateTimeActivity;

public sealed record CreateTimeActivityCommand(string Name, int SortOrder, bool Active, bool IsDefault) : ICommand<TimeActivityResponse>;

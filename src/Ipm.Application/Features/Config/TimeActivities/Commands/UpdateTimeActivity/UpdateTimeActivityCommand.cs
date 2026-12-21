using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.TimeActivities.Common;

namespace Ipm.Application.Features.Config.TimeActivities.Commands.UpdateTimeActivity;

public sealed record UpdateTimeActivityCommand(Guid Id, string Name, int SortOrder, bool Active, bool IsDefault, uint ExpectedVersion) : ICommand<TimeActivityResponse>;

using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.TimeEntries.Common;

namespace Ipm.Application.Features.Work.TimeEntries.Commands.UpdateTimeEntry;

public sealed record UpdateTimeEntryCommand(
    Guid Id, DateOnly SpentOn, decimal Hours, Guid? ActivityId, string? Comment, uint ExpectedVersion, Guid? UserId = null) : ICommand<TimeEntryResponse>;

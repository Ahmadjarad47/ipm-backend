using Ipm.Application.Abstractions.Messaging;

namespace Ipm.Application.Features.Work.TimeEntries.Commands.DeleteTimeEntry;

public sealed record DeleteTimeEntryCommand(Guid Id, uint ExpectedVersion) : ICommand;

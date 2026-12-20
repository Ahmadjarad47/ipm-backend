using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.TimeEntries.Common;

namespace Ipm.Application.Features.Work.TimeEntries.Commands.LogTime;

/// <summary>Spec 15 R1: hours on a work item; <paramref name="UserId"/> null means the caller.</summary>
public sealed record LogTimeCommand(Guid WorkItemId, DateOnly SpentOn, decimal Hours, Guid? ActivityId, string? Comment, Guid? UserId) : ICommand<TimeEntryResponse>;

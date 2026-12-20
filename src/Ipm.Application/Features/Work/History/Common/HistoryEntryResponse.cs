using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.History.Common;

/// <summary>Spec 15.2: one imported OpenProject change, newest first.</summary>
public sealed record HistoryEntryResponse(Guid Id, int Version, DateTimeOffset At, Guid ActorId, string ActorName, IReadOnlyList<HistoryChange> Changes);

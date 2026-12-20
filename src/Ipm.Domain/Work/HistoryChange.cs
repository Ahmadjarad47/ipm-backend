namespace Ipm.Domain.Work;

/// <summary>Spec 15.2: one field of an imported OpenProject change, as display text.</summary>
public sealed record HistoryChange(string Field, string? From, string? To);

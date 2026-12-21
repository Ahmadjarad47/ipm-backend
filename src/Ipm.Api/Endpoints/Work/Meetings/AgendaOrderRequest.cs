namespace Ipm.Api.Endpoints.Work.Meetings;

/// <summary>Spec 16 R4: every agenda item id, in the new order.</summary>
public sealed record AgendaOrderRequest(IReadOnlyList<Guid>? Ids);

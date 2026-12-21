using Ipm.Domain.Common;
using Ipm.Domain.Work;

namespace Ipm.Domain.Activity.Events;

/// <summary>Spec 14 R12: a new comment, so the watchers of its work item are told (those it mentions already get a mention).</summary>
public sealed record CommentAdded(
    Guid CommentId, CommentSubjectType SubjectType, Guid SubjectId, Guid AuthorId, IReadOnlyList<Guid> Mentioned, string Preview) : DomainEvent;

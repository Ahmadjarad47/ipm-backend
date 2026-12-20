using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.SavedViews.Common;

namespace Ipm.Application.Features.Work.SavedViews.Queries.GetSavedViews;

/// <summary>
/// Spec 16 R9: every private view of the caller (whatever its project), the public views for everyone, and (with <paramref name="ProjectId"/>)
/// the public views of that project.
/// </summary>
public sealed record GetSavedViewsQuery(Guid? ProjectId) : IQuery<IReadOnlyList<SavedViewResponse>>;

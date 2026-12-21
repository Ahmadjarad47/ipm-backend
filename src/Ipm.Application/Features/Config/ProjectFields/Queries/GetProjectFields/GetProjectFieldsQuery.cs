using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.ProjectFields.Common;

namespace Ipm.Application.Features.Config.ProjectFields.Queries.GetProjectFields;

/// <summary>Spec 14.2: the sections and the fields of projects, switched off ones included (the form hides them).</summary>
public sealed record GetProjectFieldsQuery : IQuery<ProjectFieldsResponse>;

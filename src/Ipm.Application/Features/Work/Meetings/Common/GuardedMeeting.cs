using Ipm.Application.Abstractions.Authentication;
using Ipm.Domain.Projects;
using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.Meetings.Common;

/// <summary>A meeting the caller may see (and, when asked for, manage), with its project and the caller access.</summary>
internal sealed record GuardedMeeting(Meeting Meeting, Project Project, UserAccess Caller);

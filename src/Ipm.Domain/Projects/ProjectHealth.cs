namespace Ipm.Domain.Projects;

/// <summary>
/// Spec 14 R6: how a project is going, as its team reports it (OpenProject's project status). Separate from the project's status, which
/// follows the project workflow; this one has no workflow and no approval.
/// </summary>
public enum ProjectHealth
{
    OnTrack = 0,
    AtRisk = 1,
    OffTrack = 2,
    NotStarted = 3,
    Finished = 4,
    Discontinued = 5,
}

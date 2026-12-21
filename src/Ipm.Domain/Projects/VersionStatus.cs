namespace Ipm.Domain.Projects;

/// <summary>Spec 14 R16/R17: an open version takes new work items; a locked or closed one keeps what it has.</summary>
public enum VersionStatus
{
    Open = 0,
    Locked = 1,
    Closed = 2,
}

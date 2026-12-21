namespace Ipm.Domain.Config;

/// <summary>Spec 14 R14: how a work item's progress percent is set: by hand, or from its status (OpenProject's status based mode).</summary>
public enum ProgressMode
{
    Manual = 0,
    Status = 1,
}

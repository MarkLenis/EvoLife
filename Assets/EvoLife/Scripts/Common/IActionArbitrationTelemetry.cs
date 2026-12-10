namespace EvoLife.Common
{
    /// <summary>Policy output compared with the action applied after planner arbitration.</summary>
    public interface IActionArbitrationTelemetry
    {
        float RawForward { get; }
        float RawTurn { get; }
        float RawSprintOrEffort { get; }
        int RawInteraction { get; }
        float AppliedForward { get; }
        float AppliedTurn { get; }
        float AppliedSprintOrEffort { get; }
        int AppliedInteraction { get; }
        float PlannerAuthority { get; }
        string OverrideReason { get; }
    }
}

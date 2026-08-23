using System.Collections.Generic;

namespace EvoLife.Common
{
    public enum EnvironmentalEventTriggerResult
    {
        Started = 0,
        AlreadyActive = 1,
        Unavailable = 2
    }

    /// <summary>
    /// Request port for configured ecological events. Environment owns effects;
    /// UI only asks the existing manager to trigger a kind.
    /// </summary>
    public interface IEnvironmentalEventCommands
    {
        void Trigger(EnvironmentalEventKind kind);

        bool CanTrigger(EnvironmentalEventKind kind);

        EnvironmentalEventTriggerResult TryTrigger(EnvironmentalEventKind kind);

        IReadOnlyList<IReadOnlyEnvironmentalEvent> ActiveEvents { get; }
    }
}

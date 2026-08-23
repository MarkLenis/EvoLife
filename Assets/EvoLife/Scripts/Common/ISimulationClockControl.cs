namespace EvoLife.Common
{
    /// <summary>
    /// Pause and speed controls owned by Simulation. UI may request these; it must not
    /// set <c>Time.timeScale</c> itself. A clock implementation may own engine time on the
    /// UI's behalf so that locomotion and animation scale along with tick systems.
    /// </summary>
    public interface ISimulationClockControl : ISimulationClock
    {
        void SetPaused(bool paused);

        void SetTimeScale(float scale);
    }
}

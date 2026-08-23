using UnityEngine;

namespace EvoLife.Common
{
    /// <summary>
    /// Presentation command port used by the guided demo. Simulation and UI do not
    /// depend on the concrete camera implementation.
    /// </summary>
    public interface IDemoCameraCommands
    {
        void ShowOverview();
        void ShowBiome(BiomeKind biome);
        bool FollowAnimal(Transform target);
        bool ShowHerd();
        bool ShowHunt();
        void ShowBirth(Transform offspring);
        void ShowEvent(EnvironmentalEventKind kind);
        void SetBiomeLabelsVisible(bool visible);
        void ReleaseToSandbox();
    }

    /// <summary>Optional visible feedback for demo-only navigation assistance.</summary>
    public interface IDemoNavigationCue
    {
        void PlayObstacleAvoidanceCue(bool sharpTurn);
    }
}

using UnityEngine;
using EvoLife.Common;

namespace EvoLife.Environment
{
    /// <summary>Deterministic four-season clock driven exclusively by simulation time.</summary>
    public sealed class SeasonManager : MonoBehaviour, ISimulationTickable, IReadOnlySeasonState
    {
        [SerializeField, Min(20f)] float seasonDurationSeconds = 300f;
        [SerializeField] SeasonKind startingSeason = SeasonKind.Spring;

        float elapsed;
        ResourceManager resources;
        SeasonKind appliedSeason;

        public SeasonKind Season { get; private set; }
        public float NormalizedSeason => Mathf.Repeat(elapsed / Mathf.Max(20f, seasonDurationSeconds), 1f);
        public float NormalizedYear => ((int)Season + NormalizedSeason) / 4f;
        public float TemperatureNormalized => Mathf.Clamp01(0.5f + 0.38f * Mathf.Sin(NormalizedYear * Mathf.PI * 2f));
        public float ForageMultiplier
        {
            get
            {
                switch (Season)
                {
                    case SeasonKind.Spring: return 1.25f;
                    case SeasonKind.Summer: return 1f;
                    case SeasonKind.Autumn: return 0.72f;
                    case SeasonKind.Winter: return 0.4f;
                    default: return 1f;
                }
            }
        }

        public void Configure(float secondsPerSeason, SeasonKind initial = SeasonKind.Spring)
        {
            seasonDurationSeconds = Mathf.Max(20f, secondsPerSeason);
            startingSeason = initial;
            elapsed = 0f;
            Season = startingSeason;
        }

        void Awake()
        {
            Season = startingSeason;
            appliedSeason = (SeasonKind)255;
            resources = FindAnyObjectByType<ResourceManager>();
        }

        public void Tick(float deltaTimeSeconds)
        {
            if (deltaTimeSeconds <= 0f) return;
            elapsed += deltaTimeSeconds;
            var offset = Mathf.FloorToInt(elapsed / Mathf.Max(20f, seasonDurationSeconds));
            Season = (SeasonKind)(((int)startingSeason + offset) % 4);
            ApplySeasonalResources();
        }

        void ApplySeasonalResources()
        {
            if (Season == appliedSeason) return;
            if (resources == null) resources = FindAnyObjectByType<ResourceManager>();
            var waterRecharge = Season == SeasonKind.Summer ? 0.75f : Season == SeasonKind.Winter ? 0.65f : 1f;
            resources?.PushEventModifiers(-100, ForageMultiplier, TemperatureNormalized - 0.5f, waterRecharge, null);
            appliedSeason = Season;
        }
    }
}

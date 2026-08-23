using System.Collections.Generic;
using UnityEngine;
using EvoLife.Common;
using EvoLife.Environment;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Presentation wrapper over <see cref="EcosystemWorldLayout"/>. Logical biomes stay in Environment.
    /// </summary>
    public static class DemoBiomeLayout
    {
        public const float WorldRadius = EcosystemWorldLayout.PlayableRadius;
        public const float VisualRadius = EcosystemWorldLayout.VisualRadius;
        public static int WaterSourceCount => EcosystemWorldLayout.WaterSites.Count;

        public static Vector3 ForestCenter => EcosystemWorldLayout.ForestCenter;
        public static Vector3 WetlandCenter => EcosystemWorldLayout.WetlandCenter;
        public static Vector3 RockyCenter => EcosystemWorldLayout.RockyCenter;
        public static Vector3 OverviewCameraPosition => new Vector3(0f, 118f, -8f);
        public static Vector3 EcologyCameraPosition => new Vector3(0f, 48f, -62f);

        public static List<BiomeZone> CreateZones()
        {
            return new List<BiomeZone>(EcosystemWorldLayout.CreateLobes());
        }

        public static PlantSpawnSettings CreateSpawnSettings(int seed = 42)
        {
            return EcosystemWorldLayout.CreateSpawnSettings(seed);
        }

        public static IReadOnlyList<Vector3> WaterPositions()
        {
            var sites = EcosystemWorldLayout.WaterSites;
            var positions = new List<Vector3>(sites.Count);
            for (var i = 0; i < sites.Count; i++)
            {
                positions.Add(sites[i].Position);
            }

            return positions;
        }
    }
}

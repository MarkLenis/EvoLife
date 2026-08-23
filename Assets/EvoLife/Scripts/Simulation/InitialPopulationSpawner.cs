using System.Collections.Generic;
using UnityEngine;
using EvoLife.Common;
using EvoLife.Environment;

namespace EvoLife.Simulation
{
    /// <summary>
    /// Places founder-generation creatures. Does not implement mating or respawn.
    /// Optional cluster lists keep herds and predators geographically separated.
    /// </summary>
    public static class InitialPopulationSpawner
    {
        const float MatePairOffset = 1.2f;
        const float MinSpacing = 1.5f;

        public static void SpawnFounders(
            CreatureSpawner spawner,
            SimulationConfig config,
            GameObject herbivorePrefab,
            GameObject predatorPrefab,
            Vector3 origin,
            System.Random random,
            IReadOnlyList<FounderClusterSpec> clusters = null)
        {
            if (spawner == null || config == null)
            {
                return;
            }

            var ecosystem = config.Ecosystem ?? new EcosystemSettings();
            if (clusters != null && clusters.Count > 0)
            {
                SpawnClusters(spawner, config, herbivorePrefab, predatorPrefab, ecosystem, clusters, random);
                return;
            }

            SpawnRole(
                spawner,
                herbivorePrefab,
                origin,
                config.InitialHerbivores,
                ecosystem.HerbivoreSpeciesId,
                CreatureRole.Herbivore,
                config.HerbivorePolicy,
                ecosystem.FounderSpawnRadius,
                random ?? new System.Random(1));
            SpawnRole(
                spawner,
                predatorPrefab,
                origin,
                config.InitialPredators,
                ecosystem.PredatorSpeciesId,
                CreatureRole.Predator,
                config.PredatorPolicy,
                ecosystem.FounderSpawnRadius,
                random ?? new System.Random(1));
        }

        static void SpawnClusters(
            CreatureSpawner spawner,
            SimulationConfig config,
            GameObject herbivorePrefab,
            GameObject predatorPrefab,
            EcosystemSettings ecosystem,
            IReadOnlyList<FounderClusterSpec> clusters,
            System.Random random)
        {
            var positionSeed = random != null ? random.Next() : 1;
            var herbivoreIndex = 0;
            var predatorIndex = 0;
            for (var i = 0; i < clusters.Count; i++)
            {
                var cluster = clusters[i];
                if (cluster == null || cluster.Count <= 0)
                {
                    continue;
                }

                var prefab = cluster.Role == CreatureRole.Predator ? predatorPrefab : herbivorePrefab;
                var species = ecosystem.SpeciesIdFor(cluster.Role);
                var policy = cluster.Role == CreatureRole.Predator ? config.PredatorPolicy : config.HerbivorePolicy;
                var index = cluster.Role == CreatureRole.Predator ? predatorIndex++ : herbivoreIndex++;
                var clusterRng = new System.Random(DeterministicSeeds.Combine(positionSeed, RoleOffset(cluster.Role) + index));
                SpawnRole(
                    spawner,
                    prefab,
                    cluster.Center,
                    cluster.Count,
                    species,
                    cluster.Role,
                    policy,
                    cluster.Radius,
                    clusterRng);
            }
        }

        static int RoleOffset(CreatureRole role)
        {
            switch (role)
            {
                case CreatureRole.Herbivore:
                    return 17;
                case CreatureRole.Predator:
                    return 4100;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(role), role, "Unhandled CreatureRole.");
            }
        }

        static void SpawnRole(
            CreatureSpawner spawner,
            GameObject prefab,
            Vector3 origin,
            int count,
            string speciesId,
            CreatureRole role,
            AgentPolicyKind policyKind,
            float radius,
            System.Random rng)
        {
            if (prefab == null || count <= 0)
            {
                return;
            }

            var placed = new List<Vector3>(count);
            for (var i = 0; i < count; i++)
            {
                var position = SampleClusterPosition(origin, radius, rng, placed, i);
                placed.Add(position);
                spawner.Spawn(
                    prefab,
                    position,
                    speciesId,
                    role,
                    genome: null,
                    policyKind,
                    generation: 0);
            }
        }

        static Vector3 SampleClusterPosition(
            Vector3 origin,
            float radius,
            System.Random rng,
            List<Vector3> existing,
            int index)
        {
            if (index == 0)
            {
                return origin + new Vector3(-MatePairOffset, 0f, 0f);
            }

            if (index == 1)
            {
                return origin + new Vector3(MatePairOffset, 0f, 0f);
            }

            var minSepSqr = MinSpacing * MinSpacing;
            for (var attempt = 0; attempt < 32; attempt++)
            {
                var angle = (float)(rng.NextDouble() * System.Math.PI * 2.0);
                var distance = radius <= 0f ? 0f : (float)rng.NextDouble() * radius;
                var candidate = origin + new Vector3(
                    Mathf.Cos(angle) * distance,
                    0f,
                    Mathf.Sin(angle) * distance);
                var tooClose = false;
                for (var i = 0; i < existing.Count; i++)
                {
                    var delta = existing[i] - candidate;
                    delta.y = 0f;
                    if (delta.sqrMagnitude < minSepSqr)
                    {
                        tooClose = true;
                        break;
                    }
                }

                if (!tooClose)
                {
                    return candidate;
                }
            }

            var fallbackAngle = index * 0.7f;
            return origin + new Vector3(Mathf.Cos(fallbackAngle) * MinSpacing * index, 0f, Mathf.Sin(fallbackAngle) * MinSpacing * index);
        }
    }
}

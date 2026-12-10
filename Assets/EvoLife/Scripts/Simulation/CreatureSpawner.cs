using System;
using UnityEngine;
using EvoLife.Common;
using EvoLife.Creatures;
using EvoLife.Genetics;

namespace EvoLife.Simulation
{
    /// <summary>
    /// Spawns creature prefabs and wires identity/genome/vitals. Does not implement AI or analytics.
    /// Genome layout is owned by Genetics; this class only calls the canonical operators API.
    /// </summary>
    public sealed class CreatureSpawner : MonoBehaviour
    {
        public event Action<GameObject> Spawned;
        [SerializeField] PopulationTracker populationTracker;
        [SerializeField] CreatureLifecycleHub lifecycleHub;
        [SerializeField] SpeciesVitalsDefinition defaultVitals;
        [SerializeField] ReproductionSystem reproductionSystem;
        [SerializeField] int nextCreatureId = 1;
        [SerializeField] Transform herbivoreRoot;
        [SerializeField] Transform predatorRoot;

        readonly IGeneticOperators geneticOperators = new DefaultGeneticOperators();
        readonly IGenomeDecoder genomeDecoder = new CanonicalGenomeDecoder();
        System.Random random = new System.Random(1);
        int policyMasterSeed = 1;
        float predatorSpeedBias;
        float founderMinAgeFraction = 0.22f;
        float founderMaxAgeFraction = 0.62f;
        float founderMinimumLifetimeSeconds;

        public void SetSeed(int seed) => random = new System.Random(seed);

        public void SetPolicyMasterSeed(int seed) => policyMasterSeed = seed;

        public void SetPredatorSpeedBias(float bias) => predatorSpeedBias = bias;

        /// <summary>Demo-only founder cohort guard. Training leaves the default unconstrained.</summary>
        public void SetFounderStability(
            float minimumAgeFraction,
            float maximumAgeFraction,
            float minimumEffectiveLifetimeSeconds)
        {
            founderMinAgeFraction = Mathf.Clamp01(minimumAgeFraction);
            founderMaxAgeFraction = Mathf.Clamp(maximumAgeFraction, founderMinAgeFraction, 0.95f);
            founderMinimumLifetimeSeconds = Mathf.Max(0f, minimumEffectiveLifetimeSeconds);
        }

        public void Configure(
            PopulationTracker tracker,
            CreatureLifecycleHub hub,
            ReproductionSystem reproduction = null,
            SpeciesVitalsDefinition vitals = null)
        {
            populationTracker = tracker;
            lifecycleHub = hub;
            reproductionSystem = reproduction;
            if (vitals != null)
            {
                defaultVitals = vitals;
            }
        }

        public void SetRuntimeParents(Transform herbivores, Transform predators)
        {
            herbivoreRoot = herbivores;
            predatorRoot = predators;
        }

        /// <summary>
        /// Resolves the genome used at spawn. Simulation may supply one; otherwise Genetics
        /// creates a founder from the canonical schema. Does not choose gene layout.
        /// </summary>
        public Genome ResolveSpawnGenome(Genome provided = null, CreatureRole role = CreatureRole.Herbivore)
        {
            if (provided != null)
            {
                return provided.Clone();
            }

            var resolved = FounderGenomeAdjuster.Apply(
                geneticOperators.CreateFounder(random), role, predatorSpeedBias);
            if (resolved != null && founderMinimumLifetimeSeconds > 0f && defaultVitals != null
                && defaultVitals.MaxAge > 0f)
            {
                var ageTrait = CanonicalGenomeSchema.Get(TraitId.MaximumAge);
                var requiredGene = ageTrait.Default * founderMinimumLifetimeSeconds / defaultVitals.MaxAge;
                if (resolved.Get(TraitId.MaximumAge) < requiredGene)
                {
                    resolved = resolved.Clone();
                    resolved.Set(TraitId.MaximumAge, requiredGene);
                }
            }

            return resolved;
        }

        public GameObject Spawn(
            GameObject prefab,
            Vector3 position,
            string speciesId,
            CreatureRole role,
            Genome genome = null,
            AgentPolicyKind policyKind = AgentPolicyKind.ScriptedBaseline,
            int generation = 0,
            CreatureId? parentA = null,
            CreatureId? parentB = null,
            bool populationIntervention = false)
        {
            if (prefab == null)
            {
                Debug.LogError("CreatureSpawner: prefab is null.");
                return null;
            }

            var instance = Instantiate(prefab, position, Quaternion.identity);
            instance.transform.rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
            SimulationLayers.Apply(instance, SimulationLayers.Creature);
            var parent = role == CreatureRole.Predator ? predatorRoot : herbivoreRoot;
            if (parent != null)
            {
                instance.transform.SetParent(parent, true);
            }
            var id = new CreatureId(nextCreatureId++);

            var identity = instance.GetComponent<CreatureIdentity>();
            if (identity != null)
            {
                identity.Assign(id, speciesId, role, generation, parentA, parentB);
            }

            var creatureGenome = instance.GetComponent<CreatureGenome>();
            var resolved = ResolveSpawnGenome(genome, role);
            if (creatureGenome != null)
            {
                creatureGenome.Initialize(resolved, genomeDecoder);
            }

            var vitals = instance.GetComponent<CreatureVitals>();
            if (vitals != null && defaultVitals != null)
            {
                var founder = generation == 0;
                var startingAge = generation == 0
                    ? defaultVitals.MaxAge
                        * (creatureGenome != null ? creatureGenome.MaxAgeMultiplier : 1f)
                        * FounderAgeFraction(id.Value, role)
                    : 0f;
                vitals.Initialize(
                    defaultVitals,
                    startingAge,
                    founder ? FounderNeedFraction(
                        id.Value,
                        role,
                        17,
                        role == CreatureRole.Predator ? 0.20f : 0.05f,
                        role == CreatureRole.Predator ? 0.55f : 0.44f) : 0f,
                    founder ? FounderNeedFraction(id.Value, role, 31, 0.03f, 0.34f) : 0f,
                    1f);
            }

            var motor = instance.GetComponent<CreatureCapabilityMotor>();
            if (motor != null && creatureGenome != null)
            {
                motor.ApplyPhenotype(creatureGenome);
                if (vitals != null && generation == 0)
                    vitals.SetEnergyRatio(FounderNeedFraction(id.Value, role, 47, 0.58f, 1f));
            }

            var policyOwner = instance.GetComponent<IPolicyKindOwner>();
            policyOwner?.SetPolicyKind(policyKind);
            var seedOwner = instance.GetComponent<IPolicySeedOwner>();
            seedOwner?.SetPolicySeed(DeterministicSeeds.ScriptedWander(policyMasterSeed, id.Value));

            populationTracker?.Register(id, role, speciesId, populationIntervention);
            lifecycleHub?.RegisterSpawned(instance);
            reproductionSystem?.Register(instance);
            Spawned?.Invoke(instance);
            return instance;
        }

        float FounderAgeFraction(int id, CreatureRole role)
        {
            var hash = unchecked(id * 1103515245 + (role == CreatureRole.Predator ? 12345 : 54321));
            var unit = (hash & 0x7fffffff) / (float)int.MaxValue;
            return Mathf.Lerp(founderMinAgeFraction, founderMaxAgeFraction, unit);
        }

        static float FounderNeedFraction(int id, CreatureRole role, int salt, float minimum, float maximum)
        {
            var hash = unchecked(id * 1103515245 + salt * 486187739
                + (role == CreatureRole.Predator ? 12345 : 54321));
            var unit = (hash & 0x7fffffff) / (float)int.MaxValue;
            return Mathf.Lerp(minimum, maximum, unit);
        }
    }
}

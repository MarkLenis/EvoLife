#if EVOLIFE_MLAGENTS
using Unity.InferenceEngine;
using Unity.MLAgents.Policies;
#endif
using UnityEngine;
using EvoLife.Common;

namespace EvoLife.AI
{
    public enum DemoPolicyMode : byte
    {
        ScriptedBaseline = 0,
        LearnedPpo = 1
    }

    public enum DemoLaunchPurpose : byte
    {
        Showcase = 0,
        Evaluation = 1
    }

    public readonly struct DemoLaunchOptions
    {
        public DemoLaunchOptions(DemoPolicyMode policy, int seed, DemoLaunchPurpose purpose)
        {
            Policy = policy;
            Seed = seed;
            Purpose = purpose;
        }

        public DemoPolicyMode Policy { get; }
        public int Seed { get; }
        public DemoLaunchPurpose Purpose { get; }
        public bool AllowsPresentationSteering => Purpose == DemoLaunchPurpose.Showcase;
    }

    [CreateAssetMenu(menuName = "EvoLife/AI/Presentation Policy Catalog", fileName = "PresentationPolicyCatalog")]
    public sealed class PresentationPolicyCatalog : ScriptableObject
    {
        public const int CurrentSchemaVersion = CreatureObservationSchemaV4.Version;
        public const int CurrentSemanticRevision = CreatureObservationSchemaV4.SemanticRevision;
        public const string CurrentSemanticHash = CreatureObservationSchemaV4.SemanticHash;
        public const int CurrentObservationSize = CreatureObservationSchemaV4.Size;
        public const int PresentationDecisionPeriod = 20;

#if EVOLIFE_MLAGENTS
        [SerializeField] ModelAsset herbivoreModel;
        [SerializeField] ModelAsset predatorModel;
#endif
        [SerializeField] int schemaVersion = CurrentSchemaVersion;
        [SerializeField] int observationSize = CurrentObservationSize;
        [SerializeField] int semanticRevision = CurrentSemanticRevision;
        [SerializeField] string semanticHash = CurrentSemanticHash;
        [SerializeField] int continuousActionSize = CreatureActionSchema.ContinuousCount;
        [SerializeField] int discreteBranchSize = CreatureActionSchema.InteractionBranchSize;
        [SerializeField] string trainingRun = "unassigned";
        [SerializeField, Min(0)] int checkpointStep;
        [SerializeField] string herbivoreSha256 = "";
        [SerializeField] string predatorSha256 = "";

        public int SchemaVersion => schemaVersion;
        public int ObservationSize => observationSize;
        public int SemanticRevision => semanticRevision;
        public string SemanticHash => semanticHash;
        public int ContinuousActionSize => continuousActionSize;
        public int DiscreteBranchSize => discreteBranchSize;
        public string TrainingRun => trainingRun;
        public int CheckpointStep => checkpointStep;
        public string HerbivoreSha256 => herbivoreSha256;
        public string PredatorSha256 => predatorSha256;

        public static PresentationPolicyCatalog LoadDefault()
        {
            var catalog = Resources.Load<PresentationPolicyCatalog>("Presentation/PresentationPolicyCatalog");
            if (catalog != null) return catalog;
            catalog = CreateInstance<PresentationPolicyCatalog>();
            catalog.trainingRun = "evolife_v3_spacing_stage5_experimental";
            catalog.checkpointStep = 0;
            catalog.herbivoreSha256 = "d48a773f5fcac37acfd36d00bed6736c135ad12600effec3c8cd120914627fbb";
            catalog.predatorSha256 = "925f37ff35f12c589edeeb9cc9b70c9d5fde6bf911084b50bff0c9d9fbfc1bf9";
#if EVOLIFE_MLAGENTS
            catalog.herbivoreModel = Resources.Load<ModelAsset>("Presentation/Models/EvoLifeHerbivore");
            catalog.predatorModel = Resources.Load<ModelAsset>("Presentation/Models/EvoLifePredator");
#endif
            return catalog;
        }
#if EVOLIFE_MLAGENTS
        public ModelAsset HerbivoreModel => herbivoreModel;
        public ModelAsset PredatorModel => predatorModel;
        public bool HasModels => herbivoreModel != null && predatorModel != null;

        public ModelAsset ModelFor(CreatureRole role) =>
            role == CreatureRole.Predator ? predatorModel : herbivoreModel;

        public void ConfigurePresentationModels(
            ModelAsset herbivore,
            ModelAsset predator,
            string run,
            int step,
            string herbivoreHash,
            string predatorHash)
        {
            herbivoreModel = herbivore;
            predatorModel = predator;
            trainingRun = string.IsNullOrWhiteSpace(run) ? "unassigned" : run;
            checkpointStep = Mathf.Max(0, step);
            herbivoreSha256 = herbivoreHash ?? string.Empty;
            predatorSha256 = predatorHash ?? string.Empty;
            schemaVersion = CurrentSchemaVersion;
            observationSize = CurrentObservationSize;
            continuousActionSize = CreatureActionSchema.ContinuousCount;
            discreteBranchSize = CreatureActionSchema.InteractionBranchSize;
            semanticRevision = CurrentSemanticRevision;
            semanticHash = CurrentSemanticHash;
        }

        public void MarkModelsAsLegacyInitializer(int revision, string hash)
        {
            semanticRevision = Mathf.Max(0, revision);
            semanticHash = hash ?? string.Empty;
        }
#endif

        public string ModelIdFor(CreatureRole role) => string.Format(
            "{0}/{1}/{2}",
            string.IsNullOrWhiteSpace(trainingRun) ? "presentation" : trainingRun,
            checkpointStep,
            role == CreatureRole.Predator ? "predator" : "herbivore");

        public bool TryConfigure(EvoLifeCreatureAgent agent, CreatureRole role, out string error)
        {
            if (agent == null)
            {
                error = "Creature has no EvoLifeCreatureAgent.";
                return false;
            }
            if (!IsReadyForInference(out error)) return false;
#if EVOLIFE_MLAGENTS
            try
            {
                // Prefabs serialize this contract so Agent.OnEnable creates the correct
                // vector sensor on its first initialization. Reapply it here as a guard
                // for generated/runtime templates before installing the model.
                agent.SetObservationContractSize(observationSize);
                // These recurrent ONNX exports require CPU-readable recurrent state;
                // Unity's ComputeShader backend throws tensor readback exceptions for
                // them. Burst is stable, while a 20-step request period keeps 72-agent
                // inference affordable. Actions continue to be applied every Academy
                // step, so locomotion remains continuous between 2.5 Hz decisions.
                const InferenceDevice inferenceDevice = InferenceDevice.Burst;
                var decisionStep = role == CreatureRole.Predator
                    ? PresentationDecisionPeriod / 2
                    : 0;
                agent.ConfigureInference(
                    ModelFor(role),
                    ModelIdFor(role),
                    inferenceDevice,
                    PresentationDecisionPeriod,
                    decisionStep);
                error = null;
                return true;
            }
            catch (System.Exception exception)
            {
                // Model import/runtime incompatibilities must degrade one creature
                // to scripted control, never abort the founder loop and leave a
                // partially constructed presentation world.
                error = "Inference configuration failed: "
                    + exception.GetType().Name + ": " + exception.Message;
                return false;
            }
#else
            error = "ML-Agents inference is not available in this build.";
            return false;
#endif
        }

        public bool Validate(out string error)
        {
            if (schemaVersion != CurrentSchemaVersion || observationSize != CurrentObservationSize)
            {
                error = "Presentation models must use observation schema v4/96.";
                return false;
            }
            if (continuousActionSize != CreatureActionSchema.ContinuousCount
                || discreteBranchSize != CreatureActionSchema.InteractionBranchSize)
            {
                error = "Presentation model action contract does not match CreatureActionSchema.";
                return false;
            }
            if (semanticRevision != CurrentSemanticRevision
                || !string.Equals(semanticHash, CurrentSemanticHash, System.StringComparison.Ordinal))
            {
                error = "Presentation models use an incompatible observation semantic revision.";
                return false;
            }
            error = null;
            return true;
        }

        public bool IsReadyForInference(out string error)
        {
            if (!Validate(out error)) return false;
#if EVOLIFE_MLAGENTS
            if (!HasModels)
            {
                error = "Presentation catalog is missing one or both ONNX models.";
                return false;
            }
#endif
            error = null;
            return true;
        }
    }
}

#if EVOLIFE_MLAGENTS
using Unity.InferenceEngine;
#endif
using UnityEngine;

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
        public const int CurrentSchemaVersion = 3;
        public const int CurrentObservationSize = 72;

#if EVOLIFE_MLAGENTS
        [SerializeField] ModelAsset herbivoreModel;
        [SerializeField] ModelAsset predatorModel;
#endif
        [SerializeField] int schemaVersion = CurrentSchemaVersion;
        [SerializeField] int observationSize = CurrentObservationSize;
        [SerializeField] int continuousActionSize = CreatureActionSchema.ContinuousCount;
        [SerializeField] int discreteBranchSize = CreatureActionSchema.InteractionBranchSize;
        [SerializeField] string trainingRun = "unassigned";
        [SerializeField, Min(0)] int checkpointStep;
        [SerializeField] string herbivoreSha256 = "";
        [SerializeField] string predatorSha256 = "";

        public int SchemaVersion => schemaVersion;
        public int ObservationSize => observationSize;
        public int ContinuousActionSize => continuousActionSize;
        public int DiscreteBranchSize => discreteBranchSize;
        public string TrainingRun => trainingRun;
        public int CheckpointStep => checkpointStep;
        public string HerbivoreSha256 => herbivoreSha256;
        public string PredatorSha256 => predatorSha256;
#if EVOLIFE_MLAGENTS
        public ModelAsset HerbivoreModel => herbivoreModel;
        public ModelAsset PredatorModel => predatorModel;
#endif

        public bool Validate(out string error)
        {
            if (schemaVersion != CurrentSchemaVersion || observationSize != CurrentObservationSize)
            {
                error = "Presentation models must use observation schema v3/72.";
                return false;
            }
            if (continuousActionSize != CreatureActionSchema.ContinuousCount
                || discreteBranchSize != CreatureActionSchema.InteractionBranchSize)
            {
                error = "Presentation model action contract does not match CreatureActionSchema.";
                return false;
            }
            error = null;
            return true;
        }
    }
}

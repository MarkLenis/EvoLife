using EvoLife.Common;

namespace EvoLife.AI
{
    /// <summary>
    /// Process-local counters used by the command-line demo soak audit. They do not feed
    /// observations, rewards, policy decisions, or training configuration.
    /// </summary>
    public static class CreatureInteractionTelemetry
    {
        public const int RoleCount = 2;
        public const int IntentCount = 12;
        static readonly int[] FailureCounts = new int[System.Enum.GetValues(typeof(InteractionFailureReason)).Length];
        static readonly int[,] ArbitrationSamples = new int[RoleCount, IntentCount];
        static readonly float[,] AuthorityTotals = new float[RoleCount, IntentCount];
        static readonly float[,] ActionErrorTotals = new float[RoleCount, IntentCount];

        public static int HerbivoreEats { get; private set; }
        public static int PredatorFeeds { get; private set; }
        public static int HerbivoreDrinks { get; private set; }
        public static int PredatorDrinks { get; private set; }
        public static int PredatorAttacks { get; private set; }
        public static int PredatorKills { get; private set; }
        public static int InteractionAttempts { get; private set; }
        public static int InteractionFailures { get; private set; }
        public static int HerbivoreInteractionAttempts { get; private set; }
        public static int PredatorInteractionAttempts { get; private set; }
        public static int HerbivoreInteractionFailures { get; private set; }
        public static int PredatorInteractionFailures { get; private set; }
        public static int PlannerSamples { get; private set; }
        public static int PlannerInterventions { get; private set; }
        public static float PlannerAuthorityTotal { get; private set; }
        public static int HuntRecoverySamples { get; private set; }

        public static void Reset()
        {
            HerbivoreEats = 0;
            PredatorFeeds = 0;
            HerbivoreDrinks = 0;
            PredatorDrinks = 0;
            PredatorAttacks = 0;
            PredatorKills = 0;
            InteractionAttempts = 0;
            InteractionFailures = 0;
            HerbivoreInteractionAttempts = 0;
            PredatorInteractionAttempts = 0;
            HerbivoreInteractionFailures = 0;
            PredatorInteractionFailures = 0;
            PlannerSamples = 0;
            PlannerInterventions = 0;
            PlannerAuthorityTotal = 0f;
            HuntRecoverySamples = 0;
            System.Array.Clear(FailureCounts, 0, FailureCounts.Length);
            System.Array.Clear(ArbitrationSamples, 0, ArbitrationSamples.Length);
            System.Array.Clear(AuthorityTotals, 0, AuthorityTotals.Length);
            System.Array.Clear(ActionErrorTotals, 0, ActionErrorTotals.Length);
        }

        public static void Record(
            CreatureRole role,
            int interaction,
            bool succeeded,
            bool killedTarget,
            InteractionFailureReason failureReason = InteractionFailureReason.None)
        {
            if (interaction != CreatureActionSchema.InteractionNone)
            {
                InteractionAttempts++;
                if (role == CreatureRole.Predator) PredatorInteractionAttempts++;
                else HerbivoreInteractionAttempts++;
                if (!succeeded && failureReason != InteractionFailureReason.Cooldown)
                {
                    InteractionFailures++;
                    if (role == CreatureRole.Predator) PredatorInteractionFailures++;
                    else HerbivoreInteractionFailures++;
                    var index = (int)failureReason;
                    if (index >= 0 && index < FailureCounts.Length) FailureCounts[index]++;
                }
            }
            if (!succeeded) return;
            switch (interaction)
            {
                case CreatureActionSchema.InteractionEat:
                    if (role == CreatureRole.Predator) PredatorFeeds++;
                    else HerbivoreEats++;
                    break;
                case CreatureActionSchema.InteractionDrink:
                    if (role == CreatureRole.Predator) PredatorDrinks++;
                    else HerbivoreDrinks++;
                    break;
                case CreatureActionSchema.InteractionAttack:
                    if (role == CreatureRole.Predator)
                    {
                        PredatorAttacks++;
                        if (killedTarget) PredatorKills++;
                    }
                    break;
            }
        }

        public static void RecordArbitration(float authority)
        {
            PlannerSamples++;
            authority = UnityEngine.Mathf.Clamp01(authority);
            PlannerAuthorityTotal += authority;
            if (authority > 0.01f) PlannerInterventions++;
        }

        public static void RecordArbitration(
            CreatureRole role,
            AnimalIntentKind intent,
            float authority,
            float rawForward,
            float rawTurn,
            float rawEffort,
            float appliedForward,
            float appliedTurn,
            float appliedEffort,
            string overrideReason = null)
        {
            RecordArbitration(authority);
            if (!string.IsNullOrEmpty(overrideReason)
                && overrideReason.StartsWith("hunt-recovery:", System.StringComparison.Ordinal))
                HuntRecoverySamples++;
            var roleIndex = role == CreatureRole.Predator ? 1 : 0;
            var intentIndex = UnityEngine.Mathf.Clamp((int)intent, 0, IntentCount - 1);
            ArbitrationSamples[roleIndex, intentIndex]++;
            AuthorityTotals[roleIndex, intentIndex] += UnityEngine.Mathf.Clamp01(authority);
            ActionErrorTotals[roleIndex, intentIndex] +=
                (UnityEngine.Mathf.Abs(rawForward - appliedForward)
                + UnityEngine.Mathf.Abs(rawTurn - appliedTurn)
                + UnityEngine.Mathf.Abs(rawEffort - appliedEffort)) / 3f;
        }

        public static int GetArbitrationSamples(CreatureRole role, AnimalIntentKind intent) =>
            ArbitrationSamples[role == CreatureRole.Predator ? 1 : 0,
                UnityEngine.Mathf.Clamp((int)intent, 0, IntentCount - 1)];

        public static float GetMeanAuthority(CreatureRole role, AnimalIntentKind intent)
        {
            var count = GetArbitrationSamples(role, intent);
            return count > 0 ? AuthorityTotals[role == CreatureRole.Predator ? 1 : 0,
                UnityEngine.Mathf.Clamp((int)intent, 0, IntentCount - 1)] / count : 0f;
        }

        public static float GetMeanActionError(CreatureRole role, AnimalIntentKind intent)
        {
            var count = GetArbitrationSamples(role, intent);
            return count > 0 ? ActionErrorTotals[role == CreatureRole.Predator ? 1 : 0,
                UnityEngine.Mathf.Clamp((int)intent, 0, IntentCount - 1)] / count : 0f;
        }

        public static int GetFailureCount(InteractionFailureReason reason)
        {
            var index = (int)reason;
            return index >= 0 && index < FailureCounts.Length ? FailureCounts[index] : 0;
        }
    }
}

using System;
using UnityEngine;

namespace EvoLife.AI
{
    /// <summary>
    /// Tunable starter reward weights. Values are experimental development defaults,
    /// not claimed optima. Keep shaping light to avoid exploits.
    /// </summary>
    [Serializable]
    public sealed class TrainingRewardSettings
    {
        [SerializeField] float aliveReward = 0.001f;
        [SerializeField] float deathPenalty = -1f;
        [SerializeField] float hungerReliefScale = 0.4f;
        [SerializeField] float thirstReliefScale = 0.4f;
        [SerializeField] float healthLossScale = 0.2f;
        [SerializeField] float energyMaintenanceScale = 0.0005f;
        [SerializeField] float criticalNeedPenalty = 0.004f;
        [SerializeField] float criticalNeedThreshold = 0.85f;
        [SerializeField] float successfulEatReward = 0.03f;
        [SerializeField] float successfulDrinkReward = 0.03f;
        [SerializeField] float successfulAttackReward = 0.05f;
        [SerializeField] float predatorKillReward = 1f;
        [SerializeField] float goalProgressScale = 0.01f;
        [SerializeField] float waterViolationPenalty = 0.02f;
        [SerializeField] float stuckPenalty = 0.01f;
        [SerializeField] float steeringJitterScale = 0.001f;
        [SerializeField] float healthySpacingReward = 0.0008f;
        [SerializeField] float crowdingPenalty = 0.008f;
        [SerializeField] float fleeProgressScale = 0.015f;
        [SerializeField] float migrationArrivalReward = 0.15f;
        [SerializeField] float huntPhaseTransitionReward = 0.03f;

        public float AliveReward
        {
            get => aliveReward;
            set => aliveReward = value;
        }

        public float DeathPenalty
        {
            get => deathPenalty;
            set => deathPenalty = value;
        }

        public float HungerReliefScale
        {
            get => hungerReliefScale;
            set => hungerReliefScale = value;
        }

        public float ThirstReliefScale
        {
            get => thirstReliefScale;
            set => thirstReliefScale = value;
        }

        public float HealthLossScale
        {
            get => healthLossScale;
            set => healthLossScale = value;
        }

        public float EnergyMaintenanceScale
        {
            get => energyMaintenanceScale;
            set => energyMaintenanceScale = value;
        }

        public float CriticalNeedPenalty
        {
            get => criticalNeedPenalty;
            set => criticalNeedPenalty = value;
        }

        public float CriticalNeedThreshold
        {
            get => criticalNeedThreshold;
            set => criticalNeedThreshold = value;
        }

        public float SuccessfulEatReward
        {
            get => successfulEatReward;
            set => successfulEatReward = value;
        }

        public float SuccessfulDrinkReward
        {
            get => successfulDrinkReward;
            set => successfulDrinkReward = value;
        }

        public float SuccessfulAttackReward
        {
            get => successfulAttackReward;
            set => successfulAttackReward = value;
        }

        public float PredatorKillReward
        {
            get => predatorKillReward;
            set => predatorKillReward = value;
        }

        public float GoalProgressScale => goalProgressScale;
        public float WaterViolationPenalty => waterViolationPenalty;
        public float StuckPenalty => stuckPenalty;
        public float SteeringJitterScale => steeringJitterScale;
        public float HealthySpacingReward => healthySpacingReward;
        public float CrowdingPenalty => crowdingPenalty;
        public float FleeProgressScale => fleeProgressScale;
        public float MigrationArrivalReward => migrationArrivalReward;
        public float HuntPhaseTransitionReward => huntPhaseTransitionReward;

        public float InteractionReward(int interaction, bool succeeded, bool killedTarget)
        {
            if (!succeeded)
            {
                return 0f;
            }

            switch (CreatureActionSchema.ClampInteraction(interaction))
            {
                case CreatureActionSchema.InteractionEat:
                    return successfulEatReward;
                case CreatureActionSchema.InteractionDrink:
                    return successfulDrinkReward;
                case CreatureActionSchema.InteractionAttack:
                    return successfulAttackReward + (killedTarget ? predatorKillReward : 0f);
                default:
                    return 0f;
            }
        }

        public static TrainingRewardSettings CreateDefault() => new TrainingRewardSettings();
    }
}

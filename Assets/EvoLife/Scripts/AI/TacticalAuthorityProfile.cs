using System;
using UnityEngine;
using EvoLife.Common;

namespace EvoLife.AI
{
    /// <summary>
    /// Defines how strongly the deterministic planner blends tactical locomotion.
    /// Intent/goal selection and final interaction validity remain planner-owned;
    /// low values deliberately leave steering and effort to the active policy.
    /// </summary>
    [Serializable]
    public sealed class TacticalAuthorityProfile
    {
        [SerializeField, Range(0f, 1f)] float resourceApproach = 0.65f;
        [SerializeField, Range(0f, 1f)] float patrolRegroupMigration = 0.35f;
        [SerializeField, Range(0f, 1f)] float stalk = 0.30f;
        [SerializeField, Range(0f, 1f)] float chase = 0.25f;
        [SerializeField, Range(0f, 1f)] float attack = 0.20f;
        [SerializeField, Range(0f, 1f)] float flee = 0.40f;
        [SerializeField, Range(0f, 0.5f)] float adaptationBoost;

        public float AdaptationBoost
        {
            get => adaptationBoost;
            set => adaptationBoost = Mathf.Clamp(value, 0f, 0.5f);
        }

        public float ForIntent(AnimalIntentKind intent)
        {
            float value;
            switch (intent)
            {
                case AnimalIntentKind.Rest:
                    return 1f;
                case AnimalIntentKind.Forage:
                case AnimalIntentKind.Drink:
                case AnimalIntentKind.Feed:
                case AnimalIntentKind.Reproduce:
                    value = resourceApproach;
                    break;
                case AnimalIntentKind.Stalk:
                    value = stalk;
                    break;
                case AnimalIntentKind.Chase:
                    value = chase;
                    break;
                case AnimalIntentKind.Attack:
                    value = attack;
                    break;
                case AnimalIntentKind.Flee:
                    value = flee;
                    break;
                default:
                    value = patrolRegroupMigration;
                    break;
            }
            return Mathf.Clamp01(value + adaptationBoost);
        }

        public static TacticalAuthorityProfile CreateShipping() => new TacticalAuthorityProfile();
    }
}

using UnityEngine;
using EvoLife.Common;
using EvoLife.Creatures;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Mirrors simulation activity into a presentation-only Animator. Root motion is
    /// always disabled; the canonical locomotion component remains authoritative.
    /// </summary>
    public sealed class CreatureAnimationPresenter : MonoBehaviour
    {
        const string ActivityParameter = "Activity";
        static readonly int ActivityId = Animator.StringToHash(ActivityParameter);
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int TurnId = Animator.StringToHash("TurnRate");
        static readonly int MovingId = Animator.StringToHash("Moving");
        static readonly int IntentId = Animator.StringToHash("Intent");
        static readonly int FeedingId = Animator.StringToHash("Feeding");
        static readonly int DrinkingId = Animator.StringToHash("Drinking");
        static readonly int RestingId = Animator.StringToHash("Resting");
        static readonly int FleeingId = Animator.StringToHash("Fleeing");
        static readonly int AttackId = Animator.StringToHash("Attack");
        static readonly int HitId = Animator.StringToHash("Hit");
        static readonly int DeathId = Animator.StringToHash("Death");

        [SerializeField] Animator animator;

        CreatureVitals vitals;
        bool hasActivityParameter;
        bool hasSpeedParameter;
        bool hasTurnParameter;
        bool hasMovingParameter;
        bool hasIntentParameter;
        bool hasFeedingParameter;
        bool hasDrinkingParameter;
        bool hasRestingParameter;
        bool hasFleeingParameter;
        bool hasAttackTrigger;
        bool hasHitTrigger;
        bool hasDeathTrigger;
        ILocomotionTelemetry locomotion;
        IReadOnlyAnimalIntent intent;
        int lastActivity = -1;
        AnimalIntentKind lastIntent = (AnimalIntentKind)255;

        public void Configure(Animator target)
        {
            animator = target;
            Bind();
        }

        void Awake() => Bind();

        void Update()
        {
            if (animator == null || vitals == null)
            {
                return;
            }

            if (locomotion != null)
            {
                if (hasSpeedParameter) animator.SetFloat(SpeedId, locomotion.ActualSpeed, 0.18f, Time.deltaTime);
                if (hasTurnParameter) animator.SetFloat(TurnId, locomotion.YawRateDegrees / 180f, 0.12f, Time.deltaTime);
                if (hasMovingParameter) animator.SetBool(MovingId, locomotion.ActualSpeed > 0.08f);
            }

            var currentIntent = intent != null ? intent.Intent : AnimalIntentKind.Patrol;
            if (hasIntentParameter) animator.SetInteger(IntentId, (int)currentIntent);
            if (hasFeedingParameter) animator.SetBool(FeedingId, currentIntent == AnimalIntentKind.Feed || currentIntent == AnimalIntentKind.Forage);
            if (hasDrinkingParameter) animator.SetBool(DrinkingId, currentIntent == AnimalIntentKind.Drink);
            if (hasRestingParameter) animator.SetBool(RestingId, currentIntent == AnimalIntentKind.Rest);
            if (hasFleeingParameter) animator.SetBool(FleeingId, currentIntent == AnimalIntentKind.Flee);
            if (currentIntent != lastIntent && currentIntent == AnimalIntentKind.Attack && hasAttackTrigger)
                animator.SetTrigger(AttackId);
            lastIntent = currentIntent;

            var activity = ToAnimationActivity(vitals, currentIntent);
            if (!hasActivityParameter || activity == lastActivity)
            {
                return;
            }

            animator.SetInteger(ActivityId, activity);
            lastActivity = activity;
        }

        void Bind()
        {
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>(true);
            }

            if (animator != null)
            {
                animator.applyRootMotion = false;
                hasActivityParameter = HasParameter(animator, ActivityId);
                hasSpeedParameter = HasParameter(animator, SpeedId, AnimatorControllerParameterType.Float);
                hasTurnParameter = HasParameter(animator, TurnId, AnimatorControllerParameterType.Float);
                hasMovingParameter = HasParameter(animator, MovingId, AnimatorControllerParameterType.Bool);
                hasIntentParameter = HasParameter(animator, IntentId, AnimatorControllerParameterType.Int);
                hasFeedingParameter = HasParameter(animator, FeedingId, AnimatorControllerParameterType.Bool);
                hasDrinkingParameter = HasParameter(animator, DrinkingId, AnimatorControllerParameterType.Bool);
                hasRestingParameter = HasParameter(animator, RestingId, AnimatorControllerParameterType.Bool);
                hasFleeingParameter = HasParameter(animator, FleeingId, AnimatorControllerParameterType.Bool);
                hasAttackTrigger = HasParameter(animator, AttackId, AnimatorControllerParameterType.Trigger);
                hasHitTrigger = HasParameter(animator, HitId, AnimatorControllerParameterType.Trigger);
                hasDeathTrigger = HasParameter(animator, DeathId, AnimatorControllerParameterType.Trigger);
            }

            if (vitals == null)
            {
                vitals = GetComponentInParent<CreatureVitals>();
            }

            if (locomotion == null)
            {
                locomotion = GetComponentInParent<ILocomotionTelemetry>();
            }

            if (intent == null) intent = GetComponentInParent<IReadOnlyAnimalIntent>();
            if (vitals != null)
            {
                vitals.HealthChanged -= OnHealthChanged;
                vitals.HealthChanged += OnHealthChanged;
                vitals.Died -= OnDied;
                vitals.Died += OnDied;
            }
        }

        void OnDestroy()
        {
            if (vitals == null) return;
            vitals.HealthChanged -= OnHealthChanged;
            vitals.Died -= OnDied;
        }

        void OnHealthChanged(HealthChangedEventArgs args)
        {
            if (args.Delta < -0.01f && animator != null && hasHitTrigger) animator.SetTrigger(HitId);
        }

        void OnDied(CreatureDiedEventArgs _)
        {
            if (animator == null) return;
            if (hasActivityParameter) animator.SetInteger(ActivityId, 4);
            if (hasDeathTrigger) animator.SetTrigger(DeathId);
        }

        static bool HasParameter(Animator target, int parameterId)
        {
            var parameters = target.parameters;
            for (var i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].nameHash == parameterId
                    && parameters[i].type == AnimatorControllerParameterType.Int)
                {
                    return true;
                }
            }

            return false;
        }

        static bool HasParameter(Animator target, int parameterId, AnimatorControllerParameterType type)
        {
            var parameters = target.parameters;
            for (var i = 0; i < parameters.Length; i++)
                if (parameters[i].nameHash == parameterId && parameters[i].type == type) return true;
            return false;
        }

        static int ToAnimationActivity(CreatureVitals state, AnimalIntentKind intent)
        {
            if (!state.IsAlive) return 4;
            if (intent == AnimalIntentKind.Attack) return 3;
            if (intent == AnimalIntentKind.Flee || intent == AnimalIntentKind.Chase) return 2;
            var activity = state.CurrentActivity;
            switch (activity)
            {
                case ActivityLevel.Idle:
                case ActivityLevel.Resting:
                    return 0;
                case ActivityLevel.Walking:
                    return 1;
                case ActivityLevel.Sprinting:
                    return 2;
                case ActivityLevel.Attacking:
                    return 3;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(activity), activity, "Unhandled ActivityLevel.");
            }
        }
    }
}

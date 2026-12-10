using UnityEngine;
using EvoLife.Common;
using EvoLife.Creatures;
using EvoLife.AI;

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
        static readonly int LocomotionRateId = Animator.StringToHash("LocomotionRate");
        static readonly int TurnId = Animator.StringToHash("TurnRate");
        static readonly int MovingId = Animator.StringToHash("Moving");
        static readonly int IntentId = Animator.StringToHash("Intent");
        static readonly int FeedingId = Animator.StringToHash("Feeding");
        static readonly int DrinkingId = Animator.StringToHash("Drinking");
        static readonly int RestingId = Animator.StringToHash("Resting");
        static readonly int SleepPhaseId = Animator.StringToHash("SleepPhase");
        static readonly int SleepMotionRateId = Animator.StringToHash("SleepMotionRate");
        static readonly int FleeingId = Animator.StringToHash("Fleeing");
        static readonly int AttackId = Animator.StringToHash("Attack");
        static readonly int HitId = Animator.StringToHash("Hit");
        static readonly int DeathId = Animator.StringToHash("Death");

        [SerializeField] Animator animator;
        [SerializeField, Min(0.1f)] float walkReferenceSpeed = 2.5f;
        [SerializeField, Min(0.1f)] float runReferenceSpeed = 6.2f;
        [SerializeField, Range(0f, 45f)] float drinkHeadDownPitch = 26f;
        [SerializeField, Min(0.2f)] float drinkInteractionHoldSeconds = 1.2f;

        CreatureVitals vitals;
        bool hasActivityParameter;
        bool hasSpeedParameter;
        bool hasLocomotionRateParameter;
        bool hasTurnParameter;
        bool hasMovingParameter;
        bool hasIntentParameter;
        bool hasFeedingParameter;
        bool hasDrinkingParameter;
        bool hasRestingParameter;
        bool hasSleepPhaseParameter;
        bool hasSleepMotionRateParameter;
        bool hasFleeingParameter;
        bool hasAttackTrigger;
        bool hasHitTrigger;
        bool hasDeathTrigger;
        ILocomotionTelemetry locomotion;
        IReadOnlyAnimalIntent intent;
        IReadOnlySleepState sleep;
        PlanarMoveActionExecutor actionExecutor;
        ICreatureIdentity identity;
        Transform visualRig;
        Vector3 visualAwakeLocalPosition;
        Quaternion visualAwakeLocalRotation;
        Vector3 visualAwakeLocalScale;
        Renderer[] visualRenderers;
        bool hasAwakeGroundReference;
        float awakeGroundOffsetFromRoot;
        Vector3 awakeGroundReferenceScale;
        float drinkPoseBlend;
        float drinkHoldSeconds;
        bool isActuallyDrinking;
        int lastActivity = -1;
        AnimalIntentKind lastIntent = (AnimalIntentKind)255;

        public float WalkReferenceSpeed => walkReferenceSpeed;
        public float RunReferenceSpeed => runReferenceSpeed;

        public void Configure(Animator target, float walkSpeed = 2.5f, float runSpeed = 6.2f)
        {
            animator = target;
            walkReferenceSpeed = Mathf.Max(0.1f, walkSpeed);
            runReferenceSpeed = Mathf.Max(walkReferenceSpeed + 0.1f, runSpeed);
            Bind();
        }

        void Awake() => Bind();

        void Update()
        {
            if (animator == null || vitals == null)
            {
                return;
            }

            // Stillness is the sleep tell. Sleep presentation never modifies the rig
            // transform; it only selects the authored clip and suppresses locomotion.
            var asleepNow = IsAsleepVisual();
            var actualSpeed = locomotion != null && !asleepNow ? locomotion.ActualSpeed : 0f;
            if (hasSpeedParameter)
            {
                if (asleepNow) animator.SetFloat(SpeedId, 0f);
                else animator.SetFloat(SpeedId, actualSpeed, 0.12f, Time.deltaTime);
            }
            if (hasLocomotionRateParameter)
            {
                // Blend thresholds are calibrated to the clip's apparent stride speed.
                // Only accelerate playback beyond the authored run reference; below it,
                // the idle/walk/run blend already scales visible foot travel.
                var playbackRate = actualSpeed > runReferenceSpeed
                    ? actualSpeed / runReferenceSpeed
                    : 1f;
                animator.SetFloat(
                    LocomotionRateId,
                    Mathf.Clamp(playbackRate, 0.85f, 1.35f),
                    0.15f,
                    Time.deltaTime);
            }
            if (hasTurnParameter && locomotion != null) animator.SetFloat(TurnId, locomotion.YawRateDegrees / 180f, 0.12f, Time.deltaTime);
            if (hasMovingParameter) animator.SetBool(MovingId, !asleepNow && actualSpeed > 0.08f);

            var currentIntent = intent != null ? intent.Intent : AnimalIntentKind.Patrol;
            if (hasIntentParameter) animator.SetInteger(IntentId, (int)currentIntent);
            if (hasFeedingParameter) animator.SetBool(FeedingId, currentIntent == AnimalIntentKind.Feed || currentIntent == AnimalIntentKind.Forage);

            // The Drinking bool must only reflect an animal that has actually arrived and
            // is drinking, not one merely travelling with Intent == Drink; otherwise the
            // pose flickers on mid-approach and reads as a standing idle at the shoreline.
            drinkHoldSeconds = Mathf.Max(0f, drinkHoldSeconds - Time.deltaTime);
            isActuallyDrinking = currentIntent == AnimalIntentKind.Drink && drinkHoldSeconds > 0f;
            if (hasDrinkingParameter) animator.SetBool(DrinkingId, isActuallyDrinking);
            var currentSleepPhase = sleep != null ? sleep.SleepPhase : SleepPhase.Awake;
            if (hasRestingParameter) animator.SetBool(RestingId, currentSleepPhase != SleepPhase.Awake);
            if (hasSleepPhaseParameter) animator.SetInteger(SleepPhaseId, (int)currentSleepPhase);
            if (hasSleepMotionRateParameter)
                animator.SetFloat(SleepMotionRateId, sleep != null ? sleep.SleepAnimationPlaybackRate : 1f);
            if (hasFleeingParameter) animator.SetBool(FleeingId, currentIntent == AnimalIntentKind.Flee);
            lastIntent = currentIntent;

            var activity = ToAnimationActivity(vitals, currentIntent);
            if (!hasActivityParameter || activity == lastActivity)
            {
                return;
            }

            animator.SetInteger(ActivityId, activity);
            lastActivity = activity;
        }

        void LateUpdate()
        {
            if (visualRig == null || vitals == null) return;

            // Drinking has a real head-low clip on the imported Deer/Wolf controllers, but
            // any rig without the Drinking parameter would otherwise stand upright with no
            // visible cue at all. Only add the procedural nose-down tilt in that fallback
            // case so it never fights or doubles up on an authored clip.
            var drinkTarget = !hasDrinkingParameter && isActuallyDrinking ? 1f : 0f;
            drinkPoseBlend = Mathf.MoveTowards(drinkPoseBlend, drinkTarget, Time.deltaTime / 0.35f);

            visualRig.localPosition = visualAwakeLocalPosition;
            visualRig.localRotation = visualAwakeLocalRotation;
            visualRig.localScale = visualAwakeLocalScale;
            if (drinkPoseBlend > 0.001f)
            {
                var drinkEased = drinkPoseBlend * drinkPoseBlend * (3f - 2f * drinkPoseBlend);
                visualRig.localRotation = Quaternion.Slerp(
                    visualAwakeLocalRotation,
                    visualAwakeLocalRotation * Quaternion.Euler(drinkHeadDownPitch, 0f, 0f),
                    drinkEased);
            }

            if (visualRenderers == null || visualRenderers.Length == 0) return;
            EnsureAwakeGroundReference();
            if (!IsAsleepVisual() && drinkPoseBlend <= 0.001f) return;

            // Bounds-derived grounding accommodates differently scaled phenotypes and
            // prevents the prone visual from floating or sinking into flat terrain. The
            // baked sleep clips fold the legs and settle the body onto the ground in rig
            // space, so a sleeping animal grounds by the same mesh-bounds rule as any
            // other pose and no longer needs a hip pin to compensate for the clip.
            if (!TryGetMinimumRendererY(out var minimumY)) return;
            if (!hasAwakeGroundReference) return;

            // Creature roots are centred for navigation/collision and therefore sit
            // above the actual terrain contact plane. Preserve the foot-to-root offset
            // measured from the imported awake pose instead of treating root Y as ground;
            // the latter lifts prone animals into the air by the collider offset.
            var targetMinimumY = vitals.transform.position.y + awakeGroundOffsetFromRoot;
            var groundingOffset = targetMinimumY - minimumY;
            visualRig.position += Vector3.up * Mathf.Clamp(groundingOffset, -2f, 2f);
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
                hasLocomotionRateParameter = HasParameter(animator, LocomotionRateId, AnimatorControllerParameterType.Float);
                if (hasLocomotionRateParameter)
                {
                    // A state speed parameter defaults to zero in a newly generated
                    // controller. Seed it immediately so the first visible stride is
                    // never frozen while the damped runtime value catches up.
                    animator.SetFloat(LocomotionRateId, 1f);
                }
                hasTurnParameter = HasParameter(animator, TurnId, AnimatorControllerParameterType.Float);
                hasMovingParameter = HasParameter(animator, MovingId, AnimatorControllerParameterType.Bool);
                hasIntentParameter = HasParameter(animator, IntentId, AnimatorControllerParameterType.Int);
                hasFeedingParameter = HasParameter(animator, FeedingId, AnimatorControllerParameterType.Bool);
                hasDrinkingParameter = HasParameter(animator, DrinkingId, AnimatorControllerParameterType.Bool);
                hasRestingParameter = HasParameter(animator, RestingId, AnimatorControllerParameterType.Bool);
                hasSleepPhaseParameter = HasParameter(animator, SleepPhaseId, AnimatorControllerParameterType.Int);
                hasSleepMotionRateParameter = HasParameter(animator, SleepMotionRateId, AnimatorControllerParameterType.Float);
                hasFleeingParameter = HasParameter(animator, FleeingId, AnimatorControllerParameterType.Bool);
                hasAttackTrigger = HasParameter(animator, AttackId, AnimatorControllerParameterType.Trigger);
                hasHitTrigger = HasParameter(animator, HitId, AnimatorControllerParameterType.Trigger);
                hasDeathTrigger = HasParameter(animator, DeathId, AnimatorControllerParameterType.Trigger);

                if (visualRig != animator.transform)
                {
                    visualRig = animator.transform;
                    visualAwakeLocalPosition = visualRig.localPosition;
                    visualAwakeLocalRotation = visualRig.localRotation;
                    visualAwakeLocalScale = visualRig.localScale;
                    visualRenderers = visualRig.GetComponentsInChildren<Renderer>(true);
                }
            }

            if (vitals == null)
            {
                vitals = GetComponentInParent<CreatureVitals>();
            }

            EnsureAwakeGroundReference();

            if (locomotion == null)
            {
                locomotion = GetComponentInParent<ILocomotionTelemetry>();
            }

            if (intent == null) intent = GetComponentInParent<IReadOnlyAnimalIntent>();
            if (sleep == null) sleep = GetComponentInParent<IReadOnlySleepState>();
            if (identity == null) identity = GetComponentInParent<ICreatureIdentity>();
            if (actionExecutor == null) actionExecutor = GetComponentInParent<PlanarMoveActionExecutor>();
            if (actionExecutor != null)
            {
                actionExecutor.InteractionResolved -= OnInteractionResolved;
                actionExecutor.InteractionResolved += OnInteractionResolved;
            }
            if (vitals != null)
            {
                vitals.HealthChanged -= OnHealthChanged;
                vitals.HealthChanged += OnHealthChanged;
                vitals.Died -= OnDied;
                vitals.Died += OnDied;
            }
        }

        void EnsureAwakeGroundReference()
        {
            if (vitals == null || visualRig == null
                || visualRenderers == null || visualRenderers.Length == 0) return;

            var currentScale = visualRig.lossyScale;
            if (hasAwakeGroundReference
                && (currentScale - awakeGroundReferenceScale).sqrMagnitude > 0.000001f)
            {
                // Phenotype and juvenile growth scale the Visual parent after Awake.
                // While prone, carry the known contact offset through that scale change;
                // while awake, recapture it from the actual rendered feet.
                if (IsAsleepVisual() && Mathf.Abs(awakeGroundReferenceScale.y) > 0.0001f)
                {
                    awakeGroundOffsetFromRoot *= Mathf.Abs(currentScale.y / awakeGroundReferenceScale.y);
                    awakeGroundReferenceScale = currentScale;
                    return;
                }
                hasAwakeGroundReference = false;
            }

            if (hasAwakeGroundReference || IsAsleepVisual()) return;
            if (!TryGetMinimumRendererY(out var minimumY)) return;
            awakeGroundOffsetFromRoot = minimumY - vitals.transform.position.y;
            awakeGroundReferenceScale = currentScale;
            hasAwakeGroundReference = true;
        }

        bool TryGetMinimumRendererY(out float minimumY)
        {
            minimumY = float.PositiveInfinity;
            if (visualRenderers == null) return false;
            for (var i = 0; i < visualRenderers.Length; i++)
            {
                var renderer = visualRenderers[i];
                if (renderer != null && renderer.enabled)
                    minimumY = Mathf.Min(minimumY, renderer.bounds.min.y);
            }
            return !float.IsInfinity(minimumY);
        }


        bool IsAsleepVisual()
        {
            if (vitals == null || !vitals.IsAlive || sleep == null) return false;
            var phase = sleep.SleepPhase;
            return phase == SleepPhase.LyingDown
                || phase == SleepPhase.Sleeping
                || phase == SleepPhase.Waking;
        }

        void OnDestroy()
        {
            if (vitals != null)
            {
                vitals.HealthChanged -= OnHealthChanged;
                vitals.Died -= OnDied;
            }
            if (actionExecutor != null) actionExecutor.InteractionResolved -= OnInteractionResolved;
        }

        void OnInteractionResolved(CreatureInteractionOutcome outcome)
        {
            if (outcome.Interaction == CreatureActionSchema.InteractionDrink)
            {
                // The ecological planner only ever requests this interaction once the
                // animal is within arrival range and facing the water, so its recurrence
                // (success or cooldown) is the presentation's ground truth for "actually
                // drinking" rather than merely travelling with Intent == Drink.
                drinkHoldSeconds = drinkInteractionHoldSeconds;
            }

            if (animator == null || !hasAttackTrigger
                || outcome.Interaction != CreatureActionSchema.InteractionAttack
                || outcome.FailureReason == InteractionFailureReason.Cooldown) return;
            animator.SetTrigger(AttackId);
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

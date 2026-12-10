using System;
using UnityEngine;
using EvoLife.Common;
using EvoLife.Creatures;
using EvoLife.Environment;

namespace EvoLife.AI
{
    /// <summary>
    /// Applies CreatureActionSchema v2 as local-forward movement, yaw turn, and optional
    /// sprint effort, then dispatches the discrete interaction through
    /// <see cref="ICreatureInteractor"/>. Uses <see cref="CreatureCapabilityMotor"/> speeds
    /// when present. If a Rigidbody is attached, motion goes through it instead of fighting
    /// Transform writes.
    /// </summary>
    public sealed class PlanarMoveActionExecutor : MonoBehaviour, IActionExecutor, ILocomotionTelemetry, IActionArbitrationTelemetry
    {
        [SerializeField] float moveSpeed = 3.5f;
        [SerializeField] float fallbackSprintSpeed = 7f;
        [SerializeField] float turnSpeedDegrees = 180f;
        [SerializeField, Min(0.1f)] float acceleration = 5.5f;
        [SerializeField, Min(0.1f)] float braking = 8f;
        [SerializeField, Min(1f)] float angularAcceleration = 540f;
        [SerializeField, Range(0.25f, 1f)] float runningTurnMultiplier = 0.58f;
        [SerializeField, Min(0f)] float waterClearance = 0.18f;
        [SerializeField, Min(0.1f)] float stuckThresholdSeconds = 3f;
        [SerializeField] CreatureCapabilityMotor motor;
        [SerializeField] CreatureVitals vitals;
        [SerializeField] EcologicalIntentController ecologicalIntent;
        [SerializeField] CreatureIdentity identity;
        [SerializeField] bool demoObstacleCollision;
        [SerializeField] bool demoAnimalSeparation;
        [SerializeField, Min(0.1f)] float demoCapsuleRadius = 0.42f;

        readonly float[] clamped = new float[CreatureActionSchema.ContinuousCount];
        ICreatureInteractor interactor;
        Rigidbody body;
        float pendingForwardSpeed;
        float pendingYawDegreesPerSecond;
        float actualForwardSpeed;
        float actualYawDegreesPerSecond;
        float lastActualSpeed;
        float measuredAcceleration;
        float stuckSeconds;
        Vector3 lastProgressPosition;
        bool resting;
        readonly RaycastHit[] navigationHits = new RaycastHit[12];
        readonly Collider[] crowdHits = new Collider[12];
        IDemoNavigationCue navigationCue;

        public int ActionSize => CreatureActionSchema.ContinuousCount;

        public float LastForward { get; private set; }

        public float LastTurn { get; private set; }

        public float LastSprintOrEffort { get; private set; }

        public int LastInteraction { get; private set; }

        public bool LastInteractionSucceeded { get; private set; }

        public bool LastInteractionKilledTarget { get; private set; }

        public int AttackInteractionCount { get; private set; }

        public int SuccessfulAttackInteractionCount { get; private set; }

        public float RawForward { get; private set; }
        public float RawTurn { get; private set; }
        public float RawSprintOrEffort { get; private set; }
        public int RawInteraction { get; private set; }
        public float AppliedForward => LastForward;
        public float AppliedTurn => LastTurn;
        public float AppliedSprintOrEffort => LastSprintOrEffort;
        public int AppliedInteraction => LastInteraction;
        public float PlannerAuthority => ecologicalIntent != null ? ecologicalIntent.LastPlannerAuthority : 0f;
        public string OverrideReason => ecologicalIntent != null ? ecologicalIntent.LastOverrideReason : "policy";

        public event Action<CreatureInteractionOutcome> InteractionResolved;

        public float DesiredSpeed => Mathf.Max(0f, pendingForwardSpeed);

        public float ActualSpeed => Mathf.Max(0f, actualForwardSpeed);

        public float Acceleration => measuredAcceleration;

        public float YawRateDegrees => actualYawDegreesPerSecond;

        public LocomotionGait Gait => ActualSpeed < 0.08f
            ? LocomotionGait.Idle
            : LastSprintOrEffort > 0.5f ? LocomotionGait.Run : LocomotionGait.Walk;

        public float StuckSeconds => stuckSeconds;

        public bool IsStuck => stuckSeconds >= stuckThresholdSeconds;

        public void BindInteractor(ICreatureInteractor value) => interactor = value;

        /// <summary>Presentation-only post-policy locomotion polish. Training never enables it.</summary>
        public void ConfigureDemoNavigation(bool obstacleCollision, bool animalSeparation)
        {
            demoObstacleCollision = obstacleCollision;
            demoAnimalSeparation = animalSeparation;
            navigationCue = GetComponent<IDemoNavigationCue>();
        }

        void Awake()
        {
            if (motor == null)
            {
                motor = GetComponent<CreatureCapabilityMotor>();
            }

            if (vitals == null)
            {
                vitals = GetComponent<CreatureVitals>();
            }

            if (ecologicalIntent == null)
            {
                ecologicalIntent = GetComponent<EcologicalIntentController>();
            }

            if (identity == null)
            {
                identity = GetComponent<CreatureIdentity>();
            }

            body = GetComponent<Rigidbody>();
            navigationCue = GetComponent<IDemoNavigationCue>();
            lastProgressPosition = transform.position;
        }

        public void ApplyActions(float[] actions) =>
            ApplyActions(actions, CreatureActionSchema.InteractionNone);

        public void ApplyActions(float[] continuousActions, int interaction)
        {
            CreatureActionSchema.ClampTo(continuousActions, clamped);
            interaction = CreatureActionSchema.ClampInteraction(interaction);
            RawForward = clamped[CreatureActionSchema.IndexForward];
            RawTurn = clamped[CreatureActionSchema.IndexTurn];
            RawSprintOrEffort = clamped[CreatureActionSchema.IndexSprintOrEffort];
            RawInteraction = interaction;
            ecologicalIntent?.FilterActions(clamped, ref interaction);
            CreatureActionSchema.ClampTo(clamped, clamped);
            // Quadrupeds turn before advancing instead of skating backwards.
            LastForward = Mathf.Max(0f, clamped[CreatureActionSchema.IndexForward]);
            LastTurn = clamped[CreatureActionSchema.IndexTurn];
            LastSprintOrEffort = clamped[CreatureActionSchema.IndexSprintOrEffort];
            LastInteraction = interaction;

            var rest = interaction == CreatureActionSchema.InteractionRest;
            resting = rest;
            var walkSpeed = motor != null ? motor.MaxSpeed : moveSpeed;
            var sprintSpeed = motor != null ? motor.SprintSpeed : fallbackSprintSpeed;
            LocalLocomotionMath.Evaluate(
                rest ? 0f : LastForward,
                rest ? 0f : clamped[CreatureActionSchema.IndexTurn],
                rest ? 0f : clamped[CreatureActionSchema.IndexSprintOrEffort],
                walkSpeed,
                sprintSpeed,
                turnSpeedDegrees,
                out pendingForwardSpeed,
                out pendingYawDegreesPerSecond);

            LastInteractionSucceeded = CreatureActionExecution.TryApplyInteraction(interactor, interaction);
            LastInteractionKilledTarget = false;
            var resolvedOutcome = new CreatureInteractionOutcome(
                interaction,
                LastInteractionSucceeded,
                false,
                interactor == null ? InteractionFailureReason.NoInteractor : InteractionFailureReason.Unavailable,
                null,
                transform.position);
            if (interactor is ICreatureInteractionOutcomeSource outcomeSource)
            {
                var outcome = outcomeSource.LastOutcome;
                if (outcome.Interaction == interaction)
                {
                    LastInteractionSucceeded = outcome.Succeeded;
                    LastInteractionKilledTarget = outcome.TargetKilled;
                    resolvedOutcome = outcome;
                }
            }
            if (interaction == CreatureActionSchema.InteractionAttack)
            {
                AttackInteractionCount++;
                if (LastInteractionSucceeded) SuccessfulAttackInteractionCount++;
            }
            CreatureInteractionTelemetry.Record(
                identity != null ? identity.Role : CreatureRole.Herbivore,
                interaction,
                LastInteractionSucceeded,
                LastInteractionKilledTarget,
                resolvedOutcome.FailureReason);
            CreatureInteractionTelemetry.RecordArbitration(
                identity != null ? identity.Role : CreatureRole.Herbivore,
                ecologicalIntent != null ? ecologicalIntent.Intent : AnimalIntentKind.Patrol,
                PlannerAuthority,
                RawForward,
                RawTurn,
                RawSprintOrEffort,
                LastForward,
                LastTurn,
                LastSprintOrEffort,
                OverrideReason);
            if (interaction != CreatureActionSchema.InteractionNone)
                InteractionResolved?.Invoke(resolvedOutcome);
        }

        void Update()
        {
            if (body != null)
            {
                return;
            }

            ApplyMotion(Time.deltaTime);
        }

        void FixedUpdate()
        {
            if (body == null)
            {
                return;
            }

            ApplyMotion(Time.fixedDeltaTime);
        }

        void ApplyMotion(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            var speedRate = pendingForwardSpeed > actualForwardSpeed ? acceleration : braking;
            actualForwardSpeed = Mathf.MoveTowards(
                actualForwardSpeed,
                Mathf.Max(0f, pendingForwardSpeed),
                speedRate * deltaTime);
            var walkSpeed = motor != null ? motor.MaxSpeed : moveSpeed;
            var sprintSpeed = motor != null ? motor.SprintSpeed : fallbackSprintSpeed;
            var normalizedSpeed = Mathf.Clamp01(actualForwardSpeed / Mathf.Max(0.01f, sprintSpeed));
            var turnLimit = Mathf.Max(1f, turnSpeedDegrees)
                * Mathf.Lerp(1f, runningTurnMultiplier, normalizedSpeed);
            var targetYaw = Mathf.Clamp(pendingYawDegreesPerSecond, -turnLimit, turnLimit);
            if (IsStuck)
            {
                // Deterministic emergency manoeuvre: brake and turn away; never teleport.
                actualForwardSpeed = Mathf.Min(actualForwardSpeed, walkSpeed * 0.25f);
                targetYaw = ((transform.position.x + transform.position.z) >= 0f ? 1f : -1f) * turnLimit;
            }
            actualYawDegreesPerSecond = Mathf.MoveTowards(
                actualYawDegreesPerSecond,
                targetYaw,
                angularAcceleration * deltaTime);
            measuredAcceleration = (actualForwardSpeed - lastActualSpeed) / deltaTime;
            lastActualSpeed = actualForwardSpeed;

            var yaw = actualYawDegreesPerSecond * deltaTime;
            if (body != null)
            {
                var rotation = Quaternion.Euler(0f, yaw, 0f) * body.rotation;
                body.MoveRotation(rotation);
                var next = body.position + rotation * Vector3.forward * (actualForwardSpeed * deltaTime);
                next = WaterBody.ProjectOutsideWater(body.position, next, waterClearance);
                next = ApplyDemoNavigation(body.position, next);
                body.MovePosition(WorldBoundsState.ClampPlanar(next));
                UpdateActivityAndProgress(next, walkSpeed, deltaTime);
                return;
            }

            if (Mathf.Abs(yaw) > 0f)
            {
                transform.Rotate(0f, yaw, 0f, Space.World);
            }

            if (actualForwardSpeed > 0.0001f)
            {
                var next = transform.position + transform.forward * (actualForwardSpeed * deltaTime);
                next = WaterBody.ProjectOutsideWater(transform.position, next, waterClearance);
                transform.position = ApplyDemoNavigation(transform.position, next);
            }

            transform.position = WorldBoundsState.ClampPlanar(transform.position);
            UpdateActivityAndProgress(transform.position, walkSpeed, deltaTime);
        }

        Vector3 ApplyDemoNavigation(Vector3 current, Vector3 desired)
        {
            if (!demoObstacleCollision && !demoAnimalSeparation) return desired;
            var move = desired - current;
            move.y = 0f;
            if (move.sqrMagnitude <= 0.000001f) return desired;

            var distance = move.magnitude;
            var direction = move / distance;
            var result = desired;
            var avoided = false;
            var sharp = false;
            if (demoObstacleCollision)
            {
                var bottom = current + Vector3.up * demoCapsuleRadius;
                var top = current + Vector3.up * 1.1f;
                var mask = (1 << SimulationLayers.WorldStatic) | (1 << SimulationLayers.Decor)
                    | (demoAnimalSeparation ? SimulationLayers.CreatureMask : 0);
                var count = Physics.CapsuleCastNonAlloc(
                    bottom, top, demoCapsuleRadius, direction, navigationHits,
                    distance + 0.06f, mask, QueryTriggerInteraction.Ignore);
                var bestDistance = float.MaxValue;
                var bestNormal = Vector3.zero;
                for (var i = 0; i < count; i++)
                {
                    var hit = navigationHits[i];
                    if (hit.collider == null || hit.collider.transform == transform
                        || hit.collider.transform.IsChildOf(transform)) continue;
                    if (hit.distance < bestDistance)
                    {
                        bestDistance = hit.distance;
                        bestNormal = hit.normal;
                    }
                }
                if (bestDistance < float.MaxValue)
                {
                    var safeDistance = Mathf.Max(0f, bestDistance - 0.04f);
                    var first = direction * safeDistance;
                    var remainder = move - direction * safeDistance;
                    var slide = Vector3.ProjectOnPlane(remainder, bestNormal);
                    result = current + first + slide * 0.82f;
                    avoided = true;
                    sharp = Vector3.Angle(move, result - current) > 28f;
                }
            }

            if (demoAnimalSeparation)
            {
                var count = Physics.OverlapSphereNonAlloc(
                    result + Vector3.up * 0.5f, demoCapsuleRadius * 1.65f,
                    crowdHits, SimulationLayers.CreatureMask, QueryTriggerInteraction.Ignore);
                var separation = Vector3.zero;
                for (var i = 0; i < count; i++)
                {
                    var other = crowdHits[i];
                    if (other == null || other.transform == transform || other.transform.IsChildOf(transform)) continue;
                    var away = result - other.transform.position;
                    away.y = 0f;
                    var sqr = away.sqrMagnitude;
                    if (sqr > 0.0001f) separation += away.normalized / Mathf.Max(0.2f, Mathf.Sqrt(sqr));
                }
                if (separation.sqrMagnitude > 0.001f)
                {
                    result += separation.normalized * Mathf.Min(0.12f, distance * 0.35f);
                    avoided = true;
                }
            }

            if (avoided) navigationCue?.PlayObstacleAvoidanceCue(sharp);
            return result;
        }

        void UpdateActivityAndProgress(Vector3 position, float walkSpeed, float deltaTime)
        {
            var delta = position - lastProgressPosition;
            delta.y = 0f;
            // Measure progress in metres/second. A fixed per-frame displacement threshold
            // incorrectly marks normal slow walking as stalled at high frame rates.
            var horizontalSpeed = delta.magnitude / Mathf.Max(0.0001f, deltaTime);
            if (DesiredSpeed > 0.2f && horizontalSpeed < 0.08f)
            {
                stuckSeconds += deltaTime;
            }
            else
            {
                stuckSeconds = Mathf.Max(0f, stuckSeconds - deltaTime * 2f);
            }

            lastProgressPosition = position;
            if (vitals == null)
            {
                return;
            }

            if (resting)
            {
                vitals.CurrentActivity = ActivityLevel.Resting;
            }
            else if (actualForwardSpeed < 0.08f)
            {
                vitals.CurrentActivity = ActivityLevel.Idle;
            }
            else
            {
                vitals.CurrentActivity = actualForwardSpeed > Mathf.Max(0.1f, walkSpeed * 1.05f)
                    ? ActivityLevel.Sprinting
                    : ActivityLevel.Walking;
            }
        }
    }
}

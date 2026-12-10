using UnityEngine;
using EvoLife.Common;
using EvoLife.Creatures;
using EvoLife.Environment;

namespace EvoLife.AI
{
    /// <summary>
    /// Stable ecological goal selector above tactical movement. It is intentionally
    /// deterministic: learned and scripted policies receive the same intent and target.
    /// </summary>
    public sealed class EcologicalIntentController : MonoBehaviour, IReadOnlyAnimalIntent, IReadOnlyThreatResponse,
        IReadOnlySleepState, IReadOnlyTacticalState, INavigationTarget
    {
        [SerializeField, Min(0.25f)] float minimumIntentSeconds = 2.5f;
        [SerializeField] CreatureVitals vitals;
        [SerializeField] CreatureIdentity identity;
        [SerializeField] SocialGroupMember group;
        [SerializeField] ResourceRegistry resources;
        [SerializeField] bool demoEscapeAssist;
        [SerializeField] TacticalAuthorityProfile authorityProfile = new TacticalAuthorityProfile();
        [SerializeField, Range(0f, 1f)] float huntRecoveryScale = 1f;

        float intentAge;
        Vector3 goal;
        bool hasGoal;
        SeasonManager seasons;
        DayNightManager dayNight;
        Vector3 patrolWaypoint;
        bool hasPatrolWaypoint;
        int patrolWaypointStep;
        float patrolPauseSeconds;
        float fleeMemorySeconds;
        float alertMemorySeconds;
        Transform threatTarget;
        Vector3 rememberedThreatPosition;
        float currentThreatDistance = float.MaxValue;
        bool currentThreatActive;
        float huntSeconds;
        float chaseSeconds;
        float huntNoProgressSeconds;
        float lastHuntTargetDistance = float.MaxValue;
        float huntRefractorySeconds;
        float postFeedRetreatSeconds;
        float sleepSeconds;
        float sleepAnimationPlaybackRate = 1f;
        float sleepPhaseSeconds;
        float pendingSleepDuration;
        SleepPhase sleepPhase;
        SleepBoutKind sleepBoutKind;
        Vector3 bedPosition;
        string sleepInterruptionReason = string.Empty;
        int sleepScheduleDay;
        int sleepScheduleMask;
        float nutritionConsumedThisFeedBout;
        Vector3 homeRangeCenter;
        bool homeRangeReady;
        IResourceNode assignedResource;
        Vector3 assignedWaterAccess;
        bool hasAssignedWaterAccess;
        Transform huntTarget;
        ResourceLease resourceLease;
        readonly IResourceNode[] resourceCandidates = new IResourceNode[24];
        readonly float[] resourceCandidateDistances = new float[24];
        readonly Collider[] bedOverlapBuffer = new Collider[12];

        public AnimalIntentKind Intent { get; private set; } = AnimalIntentKind.Patrol;
        public bool IsActivelyHunting => Intent == AnimalIntentKind.Stalk
            || Intent == AnimalIntentKind.Chase
            || Intent == AnimalIntentKind.Attack;
        public bool IsPostFeedRetreating => postFeedRetreatSeconds > 0f;
        public float HuntElapsedSeconds => Mathf.Max(0f, huntSeconds);
        public float HuntCooldownSeconds => Mathf.Max(0f, huntRefractorySeconds);
        public bool HasAttackSlot => identity == null || identity.Role != CreatureRole.Predator || CanEnterAttackSlot();
        public bool IsSleeping => sleepPhase == SleepPhase.LyingDown || sleepPhase == SleepPhase.Sleeping;
        public float SleepRemainingSeconds => Mathf.Max(0f, sleepSeconds);
        public float SleepAnimationPlaybackRate => sleepAnimationPlaybackRate;
        public SleepPhase SleepPhase => sleepPhase;
        public SleepBoutKind SleepBoutKind => sleepBoutKind;
        public Vector3 BedPosition => bedPosition;
        public string SleepInterruptionReason => sleepInterruptionReason;
        public ThreatResponseKind ThreatResponse => fleeMemorySeconds > 0f
            ? ThreatResponseKind.Flee
            : alertMemorySeconds > 0f ? ThreatResponseKind.Alert : ThreatResponseKind.None;
        public bool HasThreat => threatTarget != null || ThreatResponse != ThreatResponseKind.None;
        public Vector3 ThreatPosition => threatTarget != null ? threatTarget.position : rememberedThreatPosition;
        public float ThreatDistance => currentThreatDistance < float.MaxValue
            ? currentThreatDistance
            : HasThreat ? PlanarDistance(transform.position, rememberedThreatPosition) : float.MaxValue;
        public bool ThreatIsActivelyHunting => currentThreatActive;
        public bool HasSeasonalMigrationDestination => seasons != null
            && identity != null
            && identity.Role == CreatureRole.Herbivore
            && (seasons.Season == SeasonKind.Autumn || seasons.Season == SeasonKind.Winter);
        public Vector3 SeasonalMigrationDestination => MigrationDestination();
        public Vector3 GoalPosition => goal;
        public bool HasGoal => hasGoal;
        public float IntentAgeSeconds => intentAge;
        public Vector3 Position => goal;
        public bool IsReachable => hasGoal && !WaterBodyContains(goal);
        public float RemainingDistance => hasGoal ? PlanarDistance(transform.position, goal) : 0f;
        public float Progress01 => hasGoal ? Mathf.Clamp01(1f - RemainingDistance / 72f) : 0f;
        public float LastPlannerAuthority { get; private set; }
        public string LastOverrideReason { get; private set; } = "policy";

        /// <summary>
        /// Interaction must use the same persistent node that navigation selected.
        /// Re-querying "nearest" inside a dense patch can return a different plant and
        /// reject a creature that is already standing at its intended food source.
        /// </summary>
        public bool TryGetAssignedResource(ResourceKind kind, out IResourceNode resource)
        {
            resource = ResourceUsable(assignedResource, kind) ? assignedResource : null;
            return resource != null;
        }

        public void NotifyCarcassNutritionConsumed(float nutrition)
        {
            nutritionConsumedThisFeedBout += Mathf.Max(0f, nutrition);
        }

        /// <summary>Enables presentation-only route choice after policy output.</summary>
        public void ConfigureDemoEscapeAssist(bool enabled) => demoEscapeAssist = enabled;

        /// <summary>Training warm-up may temporarily increase planner authority.</summary>
        public void ConfigureAuthorityAdaptation(float boost)
        {
            if (authorityProfile == null) authorityProfile = TacticalAuthorityProfile.CreateShipping();
            authorityProfile.AdaptationBoost = boost;
        }

        /// <summary>
        /// Training can reduce the rescue blend so raw PPO actions must learn the same
        /// heading. Presentation keeps this at one as a starvation safety net.
        /// </summary>
        public void ConfigureHuntRecoveryScale(float scale) =>
            huntRecoveryScale = Mathf.Clamp01(scale);

        void OnDisable() => ResourceReservationService.Shared.Release(ref resourceLease);

        /// <summary>Arbitrates ecological travel and gates all interactions.</summary>
        public void FilterActions(float[] actions, ref int interaction)
        {
            if (actions == null || actions.Length < CreatureActionSchema.ContinuousCount) return;
            LastPlannerAuthority = 0f;
            LastOverrideReason = "policy";
            if (Intent != AnimalIntentKind.Flee && hasGoal)
            {
                var toGoal = goal - transform.position;
                toGoal.y = 0f;
                var distance = toGoal.magnitude;
                var angle = distance > 0.01f ? Vector3.SignedAngle(transform.forward, toGoal, Vector3.up) : 0f;
                var goalTurn = Mathf.Clamp(angle / 55f, -1f, 1f);
                var arrivalRadius = ArrivalRadius(Intent);
                var goalForward = ArrivalSpeed01(distance, arrivalRadius)
                    * Mathf.Clamp01(1f - Mathf.Abs(angle) / 130f);
                if (authorityProfile == null) authorityProfile = TacticalAuthorityProfile.CreateShipping();
                var authority = authorityProfile.ForIntent(Intent);
                if (identity != null && identity.Role == CreatureRole.Predator && IsHuntIntent(Intent))
                {
                    var baseAuthority = authority;
                    var recoveryAuthority = PredationEcology.HuntPlannerAuthority(
                        Intent,
                        authority,
                        Ratio(vitals != null ? vitals.Hunger : 0f, vitals != null ? vitals.MaxHunger : 1f),
                        huntNoProgressSeconds);
                    authority = Mathf.Lerp(authority, recoveryAuthority, huntRecoveryScale);
                    if (authority > baseAuthority + 0.001f)
                        RecordOverride(authority, "hunt-recovery:" + Intent);
                }
                var needRatio = 0f;
                if (vitals != null)
                {
                    if (Intent == AnimalIntentKind.Drink)
                        needRatio = Ratio(vitals.Thirst, vitals.MaxThirst);
                    else if (Intent == AnimalIntentKind.Forage || Intent == AnimalIntentKind.Feed)
                        needRatio = Ratio(vitals.Hunger, vitals.MaxHunger);
                }
                if (Intent == AnimalIntentKind.Drink
                    || Intent == AnimalIntentKind.Forage
                    || Intent == AnimalIntentKind.Feed)
                {
                    var emergency = Mathf.InverseLerp(0.68f, 0.96f, needRatio);
                    var ceiling = Intent == AnimalIntentKind.Feed ? 0.95f : 0.88f;
                    authority = Mathf.Max(authority, Mathf.Lerp(authority, ceiling, emergency));
                }
                var goalEffort = Intent == AnimalIntentKind.Migrate ? 0.45f
                    : Intent == AnimalIntentKind.Stalk ? 0.28f
                    : Intent == AnimalIntentKind.Chase ? 1f
                    : Intent == AnimalIntentKind.Attack ? 0.72f
                    : Intent == AnimalIntentKind.Drink || Intent == AnimalIntentKind.Forage
                        ? Mathf.Lerp(0.22f, 0.52f, Mathf.InverseLerp(0.55f, 0.96f, needRatio))
                    : Intent == AnimalIntentKind.Feed
                        ? Mathf.Lerp(0.45f, 0.78f, needRatio)
                    : 0.15f;
                actions[CreatureActionSchema.IndexTurn] = Mathf.Lerp(
                    actions[CreatureActionSchema.IndexTurn], goalTurn, authority);
                actions[CreatureActionSchema.IndexForward] = Mathf.Lerp(
                    actions[CreatureActionSchema.IndexForward], goalForward, authority);
                actions[CreatureActionSchema.IndexSprintOrEffort] = Mathf.Lerp(
                    actions[CreatureActionSchema.IndexSprintOrEffort], goalEffort, authority);
                if (LastPlannerAuthority < authority - 0.001f)
                    RecordOverride(authority, "goal:" + Intent);
            }

            if (Intent == AnimalIntentKind.Rest && sleepPhase != SleepPhase.SeekingBed)
            {
                actions[CreatureActionSchema.IndexForward] = 0f;
                actions[CreatureActionSchema.IndexTurn] = 0f;
                actions[CreatureActionSchema.IndexSprintOrEffort] = 0f;
                interaction = CreatureActionSchema.InteractionRest;
                RecordOverride(1f, "rest");
            }
            else if (hasGoal
                && RemainingDistance <= (Intent == AnimalIntentKind.Attack ? 2.8f : 2.2f)
                && FacingGoal(95f))
            {
                if (Intent == AnimalIntentKind.Forage || Intent == AnimalIntentKind.Feed) interaction = CreatureActionSchema.InteractionEat;
                else if (Intent == AnimalIntentKind.Drink) interaction = CreatureActionSchema.InteractionDrink;
                else if (Intent == AnimalIntentKind.Attack) interaction = CreatureActionSchema.InteractionAttack;
                else if (Intent == AnimalIntentKind.Reproduce) interaction = CreatureActionSchema.InteractionReproduceRequest;
                RecordOverride(1f, "interaction:" + Intent);
            }
            interaction = ValidInteraction(interaction);

            ApplyLocalSeparation(actions);
            ApplyThreatAvoidance(actions);
        }

        void RecordOverride(float authority, string reason)
        {
            if (authority < LastPlannerAuthority) return;
            LastPlannerAuthority = Mathf.Clamp01(authority);
            LastOverrideReason = string.IsNullOrEmpty(reason) ? "planner" : reason;
        }

        void ApplyThreatAvoidance(float[] actions)
        {
            if (identity == null || identity.Role != CreatureRole.Herbivore
                || ThreatResponse == ThreatResponseKind.None) return;

            var threatPosition = ThreatPosition;
            var away = transform.position - threatPosition;
            away.y = 0f;
            if (away.sqrMagnitude < 0.001f)
                away = Quaternion.Euler(0f, (StableSelector() & 1) == 0 ? 90f : -90f, 0f) * transform.forward;
            if (ThreatResponse == ThreatResponseKind.Alert)
            {
                // Vigilance is a controlled walking withdrawal: stay grouped and watchful,
                // but actually leave the risk band instead of freezing inside it. Critical
                // hunger/thirst softens passive withdrawal; the hard flee band above does not.
                var withdrawAngle = Vector3.SignedAngle(transform.forward, away.normalized, Vector3.up);
                var need = vitals != null
                    ? Mathf.Max(Ratio(vitals.Hunger, vitals.MaxHunger), Ratio(vitals.Thirst, vitals.MaxThirst))
                    : 0f;
                var vigilance = PredationEcology.VigilanceWeight(need);
                var withdrawTurn = Mathf.Clamp(withdrawAngle / 65f, -1f, 1f);
                actions[CreatureActionSchema.IndexTurn] = Mathf.Lerp(
                    actions[CreatureActionSchema.IndexTurn], withdrawTurn, vigilance);
                var facingSafety = Mathf.Clamp01(1f - Mathf.Abs(withdrawAngle) / 120f);
                var withdrawForward = Mathf.Clamp(
                    Mathf.Max(actions[CreatureActionSchema.IndexForward], 0.42f * facingSafety),
                    0f,
                    0.55f * facingSafety);
                actions[CreatureActionSchema.IndexForward] = Mathf.Lerp(
                    actions[CreatureActionSchema.IndexForward], withdrawForward, vigilance);
                actions[CreatureActionSchema.IndexSprintOrEffort] = Mathf.Lerp(
                    actions[CreatureActionSchema.IndexSprintOrEffort],
                    Mathf.Min(actions[CreatureActionSchema.IndexSprintOrEffort], 0.18f),
                    vigilance);
                RecordOverride(vigilance, "threat:alert");
                return;
            }

            if (demoEscapeAssist)
                away = DemoEscapeSteering.ChooseRuntimeDirection(transform, threatPosition);

            var angle = Vector3.SignedAngle(transform.forward, away.normalized, Vector3.up);
            var urgency = Mathf.Clamp01((PredationEcology.ActiveFleeDistance - ThreatDistance)
                / PredationEcology.HardSafetyDistance);
            if (authorityProfile == null) authorityProfile = TacticalAuthorityProfile.CreateShipping();
            var fleeAuthority = authorityProfile.ForIntent(AnimalIntentKind.Flee);
            var escapeTurn = Mathf.Clamp(angle / 48f, -1f, 1f);
            actions[CreatureActionSchema.IndexTurn] = Mathf.Lerp(
                actions[CreatureActionSchema.IndexTurn], escapeTurn, fleeAuthority);
            var facingEscape = Mathf.Clamp01(1f - Mathf.Abs(angle) / 115f);
            var escapeForward = Mathf.Lerp(0.45f, 1f, urgency) * facingEscape;
            var escapeEffort = Mathf.Lerp(0.55f, 1f, urgency);
            actions[CreatureActionSchema.IndexForward] = Mathf.Lerp(
                actions[CreatureActionSchema.IndexForward],
                Mathf.Max(actions[CreatureActionSchema.IndexForward], escapeForward),
                fleeAuthority);
            actions[CreatureActionSchema.IndexSprintOrEffort] = Mathf.Lerp(
                actions[CreatureActionSchema.IndexSprintOrEffort],
                Mathf.Max(actions[CreatureActionSchema.IndexSprintOrEffort], escapeEffort),
                fleeAuthority);
            RecordOverride(fleeAuthority, "threat:flee");
        }

        void ApplyLocalSeparation(float[] actions)
        {
            if (group == null || group.SeparationStrength <= 0f || group.SeparationDirection.sqrMagnitude < 0.001f)
                return;
            var angle = Vector3.SignedAngle(transform.forward, group.SeparationDirection, Vector3.up);
            var separationTurn = Mathf.Clamp(angle / 55f, -1f, 1f);
            var authority = Mathf.Lerp(0.55f, 1f, group.SeparationStrength);
            actions[CreatureActionSchema.IndexTurn] = Mathf.Lerp(
                actions[CreatureActionSchema.IndexTurn], separationTurn, authority);
            var facingEscape = Mathf.Clamp01(1f - Mathf.Abs(angle) / 100f);
            var escapeSpeed = group.SeparationStrength * facingEscape * 0.8f;
            actions[CreatureActionSchema.IndexForward] = Mathf.Max(
                actions[CreatureActionSchema.IndexForward] * Mathf.Lerp(1f, 0.35f, group.SeparationStrength),
                escapeSpeed);
            actions[CreatureActionSchema.IndexSprintOrEffort] = Mathf.Min(
                actions[CreatureActionSchema.IndexSprintOrEffort], 0.35f);
            RecordOverride(authority, "separation");
        }

        int ValidInteraction(int requested)
        {
            switch (requested)
            {
                case CreatureActionSchema.InteractionEat:
                    return (Intent == AnimalIntentKind.Forage || Intent == AnimalIntentKind.Feed) && RemainingDistance <= 2.2f && FacingGoal(100f) ? requested : CreatureActionSchema.InteractionNone;
                case CreatureActionSchema.InteractionDrink:
                    return Intent == AnimalIntentKind.Drink && RemainingDistance <= 2.2f && FacingGoal(105f) ? requested : CreatureActionSchema.InteractionNone;
                case CreatureActionSchema.InteractionAttack:
                    return Intent == AnimalIntentKind.Attack && RemainingDistance <= 2.8f && FacingGoal(100f) ? requested : CreatureActionSchema.InteractionNone;
                case CreatureActionSchema.InteractionRest:
                    return Intent == AnimalIntentKind.Rest ? requested : CreatureActionSchema.InteractionNone;
                case CreatureActionSchema.InteractionReproduceRequest:
                    return Intent == AnimalIntentKind.Reproduce ? requested : CreatureActionSchema.InteractionNone;
                default:
                    return CreatureActionSchema.InteractionNone;
            }
        }

        bool FacingGoal(float maximumDegrees)
        {
            if (!hasGoal) return false;
            var direction = goal - transform.position;
            direction.y = 0f;
            return direction.sqrMagnitude < 0.001f || Vector3.Angle(transform.forward, direction) <= maximumDegrees;
        }

        void Awake()
        {
            if (vitals == null) vitals = GetComponent<CreatureVitals>();
            if (identity == null) identity = GetComponent<CreatureIdentity>();
            if (group == null) group = GetComponent<SocialGroupMember>();
            if (resources == null) resources = FindFirstObjectByType<ResourceRegistry>();
            seasons = FindFirstObjectByType<SeasonManager>();
            dayNight = FindFirstObjectByType<DayNightManager>();
            patrolWaypointStep = Mathf.Abs(identity != null ? identity.Id.Value : 1) % 11;
            if (vitals != null)
            {
                vitals.HealthChanged += OnHealthChanged;
                vitals.Died += OnDied;
            }
        }

        void OnDestroy()
        {
            if (vitals != null)
            {
                vitals.HealthChanged -= OnHealthChanged;
                vitals.Died -= OnDied;
            }
            ResourceReservationService.Shared.Release(ref resourceLease);
        }

        void OnHealthChanged(HealthChangedEventArgs args)
        {
            if (args.CurrentHealth < args.PreviousHealth) InterruptSleep("damage", true);
        }

        void OnDied(CreatureDiedEventArgs _)
        {
            if (sleepPhase != SleepPhase.Awake) FinishSleep("death");
            ResourceReservationService.Shared.Release(ref resourceLease);
        }

        void FixedUpdate()
        {
            if (!homeRangeReady)
            {
                homeRangeCenter = transform.position;
                homeRangeCenter.y = 0f;
                homeRangeReady = true;
            }
            intentAge += Time.fixedDeltaTime;
            if (vitals == null || !vitals.IsAlive) return;
            fleeMemorySeconds = Mathf.Max(0f, fleeMemorySeconds - Time.fixedDeltaTime);
            alertMemorySeconds = Mathf.Max(0f, alertMemorySeconds - Time.fixedDeltaTime);
            huntRefractorySeconds = Mathf.Max(0f, huntRefractorySeconds - Time.fixedDeltaTime);
            postFeedRetreatSeconds = Mathf.Max(0f, postFeedRetreatSeconds - Time.fixedDeltaTime);
            UpdateSleepState(Time.fixedDeltaTime);
            patrolPauseSeconds = Mathf.Max(0f, patrolPauseSeconds - Time.fixedDeltaTime);
            UpdateThreatAssessment();
            if (IsHuntIntent(Intent))
            {
                huntSeconds += Time.fixedDeltaTime;
                if (Intent == AnimalIntentKind.Chase || Intent == AnimalIntentKind.Attack)
                    chaseSeconds += Time.fixedDeltaTime;
                UpdateHuntProgress(Time.fixedDeltaTime);
            }
            var wasHunting = IsHuntIntent(Intent);
            var next = SelectIntent();
            var joiningPackHunt = identity != null && identity.Role == CreatureRole.Predator
                && IsHuntIntent(next) && group != null
                && SocialGroupMember.TryGetPackHuntTarget(group.GroupId, out _);
            if (next != Intent && (IsUrgent(next)
                || IsCriticalNeedIntent(next)
                || joiningPackHunt
                || next == AnimalIntentKind.Regroup && ThreatResponse == ThreatResponseKind.Alert
                || intentAge >= minimumIntentSeconds))
            {
                if (wasHunting && !IsHuntIntent(next) && next != AnimalIntentKind.Feed)
                {
                    // Losing contact is a failed hunt, not permission to reacquire the
                    // same herd on the next decision tick.
                    huntRefractorySeconds = Mathf.Max(
                        huntRefractorySeconds,
                        PredationEcology.FailedHuntCooldownSeconds);
                    BeginSleep(PredationEcology.FailedHuntRestSeconds, SleepBoutKind.FailedHunt);
                }
                if (next == AnimalIntentKind.Feed) nutritionConsumedThisFeedBout = 0f;
                Intent = next;
                intentAge = 0f;
                ResourceReservationService.Shared.Release(ref resourceLease);
                assignedResource = null;
                hasAssignedWaterAccess = false;
                if (next != AnimalIntentKind.Stalk
                    && next != AnimalIntentKind.Chase
                    && next != AnimalIntentKind.Attack)
                    huntTarget = null;
                if (next != AnimalIntentKind.Stalk && next != AnimalIntentKind.Chase && next != AnimalIntentKind.Attack)
                {
                    huntSeconds = 0f;
                    chaseSeconds = 0f;
                    huntNoProgressSeconds = 0f;
                    lastHuntTargetDistance = float.MaxValue;
                }
                if (next != AnimalIntentKind.Patrol)
                {
                    hasPatrolWaypoint = false;
                    patrolPauseSeconds = 0f;
                }
            }
            ResolveGoal();
        }

        AnimalIntentKind SelectIntent()
        {
            var energy = Ratio(vitals.Energy, vitals.MaxEnergy);
            var thirst = Ratio(vitals.Thirst, vitals.MaxThirst);
            var hunger = Ratio(vitals.Hunger, vitals.MaxHunger);
            if (identity != null && identity.Role == CreatureRole.Herbivore)
            {
                // Immediate safety always outranks hunger and thirst. Mid-range risk
                // becomes vigilance/regrouping, not perpetual full-speed flight.
                if (ThreatResponse == ThreatResponseKind.Flee)
                {
                    InterruptSleep("danger", true);
                    return AnimalIntentKind.Flee;
                }
                // Sleep is interruptible by danger or critical needs. While it remains
                // safe, the planner owns a full stop in both scripted and PPO modes.
                if (sleepPhase != SleepPhase.Awake && thirst < 0.68f && hunger < 0.76f)
                    return AnimalIntentKind.Rest;
                if (sleepPhase != SleepPhase.Awake)
                    InterruptSleep("critical_need", false);
                // The main bedding bout outranks mild food/water pressure, otherwise a
                // persistent ecosystem keeps almost every deer grazing through the night.
                if (ThreatResponse != ThreatResponseKind.Alert
                    && TryBeginScheduledSleep(CreatureRole.Herbivore, hunger, thirst))
                    return AnimalIntentKind.Rest;
                // Finish a feeding/drinking bout once the animal has paid the travel cost.
                // Without this hysteresis deer take one bite, leave, and eventually starve
                // while commuting between otherwise abundant plants.
                if (Intent == AnimalIntentKind.Drink && thirst > 0.08f) return AnimalIntentKind.Drink;
                if (Intent == AnimalIntentKind.Forage && hunger > 0.08f) return AnimalIntentKind.Forage;
                if (thirst > 0.30f) return AnimalIntentKind.Drink;
                if (hunger > 0.28f) return AnimalIntentKind.Forage;
                // Passive vigilance yields to an unmet physiological need. A predator
                // entering the hard flee band still interrupts the bout above.
                if (ThreatResponse == ThreatResponseKind.Alert) return AnimalIntentKind.Regroup;
                if (energy < 0.22f)
                {
                    BeginSleep(8f, SleepBoutKind.EnergyRecovery);
                    return AnimalIntentKind.Rest;
                }
                if (group != null && PlanarDistance(transform.position, group.GroupCenter) > 10f) return AnimalIntentKind.Regroup;
                if (ShouldMigrate()) return AnimalIntentKind.Migrate;
                if (energy > 0.72f && Ratio(vitals.Age, vitals.MaxAge) > 0.18f
                    && TryNearestRole(CreatureRole.Herbivore, out _, out var mateDistance) && mateDistance < 2.5f)
                    return AnimalIntentKind.Reproduce;
                return AnimalIntentKind.Patrol;
            }

            // Rest is planner-owned, so both scripted and PPO control visibly stop.
            // Critical thirst or hunger can interrupt sleep; ordinary nearby prey cannot.
            if (sleepPhase != SleepPhase.Awake && thirst < 0.68f && hunger < 0.82f)
                return AnimalIntentKind.Rest;
            if (sleepPhase != SleepPhase.Awake)
                InterruptSleep("critical_need", false);
            if (Intent == AnimalIntentKind.Feed
                && ((nutritionConsumedThisFeedBout > 0f && hunger <= 0.12f)
                    || nutritionConsumedThisFeedBout >= 60f))
            {
                // A successful pack eats to satiation, beds briefly, then leaves the
                // kill area instead of treating the next prey as another waypoint.
                BeginSleep(PredationEcology.SuccessfulFeedRestSeconds, SleepBoutKind.PostFeed);
                postFeedRetreatSeconds = PredationEcology.PostFeedRetreatSeconds;
                huntRefractorySeconds = Mathf.Max(
                    huntRefractorySeconds,
                    PredationEcology.SuccessfulHuntCooldownSeconds);
                return AnimalIntentKind.Rest;
            }
            if (postFeedRetreatSeconds > 0f) return AnimalIntentKind.Patrol;
            if (huntSeconds > PredationEcology.MaximumHuntBoutSeconds
                || chaseSeconds > PredationEcology.MaximumChaseSeconds
                || (huntSeconds > 6f && energy < 0.26f))
            {
                // Most wild deer chases fail. A real abandonment period keeps wolves from
                // instantly reacquiring the same animal and visibly looping forever.
                BeginSleep(PredationEcology.FailedHuntRestSeconds, SleepBoutKind.FailedHunt);
                huntRefractorySeconds = PredationEcology.FailedHuntCooldownSeconds;
                huntSeconds = 0f;
                chaseSeconds = 0f;
                huntNoProgressSeconds = 0f;
                lastHuntTargetDistance = float.MaxValue;
                if (group != null) SocialGroupMember.ClearPackHuntTarget(group.GroupId);
                return AnimalIntentKind.Rest;
            }
            var activePackHunt = group != null
                && SocialGroupMember.TryGetPackHuntTarget(group.GroupId, out _);
            // A genuine, leased pack call outranks noncritical resource errands. This
            // creates a readable coordinated hunt while critical thirst/energy and an
            // already-started sleep bout remain legitimate reasons not to participate.
            if (activePackHunt && thirst < 0.68f && energy > 0.18f
                && TryHuntTarget(PredationEcology.HuntSearchRange(
                    seasons != null ? seasons.Season : SeasonKind.Spring, hunger), out _, out var sharedPreyDistance))
            {
                if (sharedPreyDistance < 2.8f && CanEnterAttackSlot()) return AnimalIntentKind.Attack;
                return sharedPreyDistance < 8.5f ? AnimalIntentKind.Chase : AnimalIntentKind.Stalk;
            }
            if (Intent == AnimalIntentKind.Drink && thirst > 0.08f) return AnimalIntentKind.Drink;
            if (thirst > 0.30f) return AnimalIntentKind.Drink;
            // Edible carrion outranks energy-recovery sleep when hunger is severe.
            // Previously an exhausted wolf at 100% hunger could rest beside a kill.
            if (CarcassFood.TryFindNearest(
                    transform.position,
                    PredationEcology.CarcassSearchRange(hunger),
                    out _,
                    out _)
                && hunger > 0.02f)
                return AnimalIntentKind.Feed;
            if (energy < 0.24f)
            {
                BeginSleep(10f, SleepBoutKind.EnergyRecovery);
                return AnimalIntentKind.Rest;
            }
            if (TryBeginScheduledSleep(CreatureRole.Predator, hunger, thirst)) return AnimalIntentKind.Rest;
            var season = seasons != null ? seasons.Season : SeasonKind.Spring;
            var huntRange = PredationEcology.HuntSearchRange(season, hunger);
            var packKey = group != null ? group.GroupId : StableSelector();
            var day = dayNight != null ? Mathf.Max(1, dayNight.DayNumber) : 1;
            var timeOfDay = dayNight != null ? dayNight.NormalizedTimeOfDay : 0f;
            var packHasActiveHunt = group != null
                && SocialGroupMember.TryGetPackHuntTarget(group.GroupId, out _);
            if (!packHasActiveHunt && group != null && group.GroupMemberCount > 1
                && PlanarDistance(transform.position, group.GroupCenter) > 8f)
                return AnimalIntentKind.Regroup;
            // Hunger opens a hunt. Proximity alone must never turn a satiated wolf back
            // into a chase immediately after it leaves a carcass. Packs use staggered
            // dawn/dusk windows so the whole map does not become one continuous pursuit.
            if (PredationEcology.CanStartHunt(hunger, huntRefractorySeconds)
                && ((packHasActiveHunt && hunger > 0.02f)
                    || (hunger > PredationEcology.CircadianHuntHungerThreshold(season, timeOfDay)
                        && PredationEcology.IsPackHuntWindowOpen(packKey, day, timeOfDay, hunger)))
                && TryHuntTarget(huntRange, out _, out var preyDistance))
            {
                if (preyDistance < 2.8f && CanEnterAttackSlot()) return AnimalIntentKind.Attack;
                if (preyDistance < 8.5f) return AnimalIntentKind.Chase;
                return AnimalIntentKind.Stalk;
            }
            if (group != null && PlanarDistance(transform.position, group.GroupCenter) > 8f) return AnimalIntentKind.Regroup;
            if (energy > 0.76f && Ratio(vitals.Age, vitals.MaxAge) > 0.2f
                && TryNearestRole(CreatureRole.Predator, out _, out var packMateDistance) && packMateDistance < 2.5f)
                return AnimalIntentKind.Reproduce;
            return AnimalIntentKind.Patrol;
        }

        void BeginSleep(float seconds, SleepBoutKind kind)
        {
            seconds = Mathf.Max(0f, seconds);
            if (sleepPhase != SleepPhase.Awake)
            {
                sleepSeconds = Mathf.Max(sleepSeconds, seconds);
                pendingSleepDuration = Mathf.Max(pendingSleepDuration, seconds);
                return;
            }

            sleepBoutKind = kind;
            sleepInterruptionReason = string.Empty;
            sleepAnimationPlaybackRate = 1f;
            pendingSleepDuration = seconds;
            sleepSeconds = seconds;
            bedPosition = ResolveBedPosition();
            sleepPhase = SleepPhase.SeekingBed;
            sleepPhaseSeconds = 8f;
        }

        void UpdateSleepState(float deltaTime)
        {
            if (sleepPhase == SleepPhase.Awake) return;
            if (sleepPhase == SleepPhase.SeekingBed)
            {
                sleepPhaseSeconds = Mathf.Max(0f, sleepPhaseSeconds - deltaTime);
                if (PlanarDistance(transform.position, bedPosition) <= 1.15f)
                {
                    sleepPhase = SleepPhase.LyingDown;
                    sleepPhaseSeconds = identity != null && identity.Role == CreatureRole.Predator ? 0.8f : 0.9f;
                    sleepSeconds = pendingSleepDuration;
                }
                else if (sleepPhaseSeconds <= 0f)
                {
                    FinishSleep("bed_unreachable");
                }
                return;
            }
            if (sleepPhase == SleepPhase.LyingDown)
            {
                sleepPhaseSeconds = Mathf.Max(0f, sleepPhaseSeconds - deltaTime);
                if (sleepPhaseSeconds <= 0f) sleepPhase = SleepPhase.Sleeping;
                return;
            }
            if (sleepPhase == SleepPhase.Sleeping)
            {
                sleepSeconds = Mathf.Max(0f, sleepSeconds - deltaTime);
                if (sleepSeconds <= 0f)
                {
                    sleepPhase = SleepPhase.Waking;
                    sleepPhaseSeconds = NormalWakeDuration();
                    sleepAnimationPlaybackRate = 1f;
                }
                return;
            }
            sleepPhaseSeconds = Mathf.Max(0f, sleepPhaseSeconds - deltaTime);
            if (sleepPhaseSeconds <= 0f) FinishSleep(sleepInterruptionReason);
        }

        void InterruptSleep(string reason, bool urgent)
        {
            if (sleepPhase == SleepPhase.Awake || sleepPhase == SleepPhase.Waking) return;
            sleepInterruptionReason = reason ?? string.Empty;
            sleepPhase = SleepPhase.Waking;
            var authoredWakeDuration = NormalWakeDuration();
            sleepPhaseSeconds = urgent ? 0.25f : authoredWakeDuration;
            sleepAnimationPlaybackRate = authoredWakeDuration / sleepPhaseSeconds;
            sleepSeconds = 0f;
        }

        float NormalWakeDuration() =>
            identity != null && identity.Role == CreatureRole.Predator ? 0.7f : 0.8f;

        void FinishSleep(string reason)
        {
            sleepInterruptionReason = reason ?? string.Empty;
            sleepPhase = SleepPhase.Awake;
            sleepBoutKind = SleepBoutKind.None;
            sleepAnimationPlaybackRate = 1f;
            sleepPhaseSeconds = 0f;
            sleepSeconds = 0f;
            pendingSleepDuration = 0f;
        }

        Vector3 ResolveBedPosition()
        {
            var anchor = group != null ? group.GroupCenter : transform.position;
            var heading = group != null ? group.GroupHeading : transform.forward;
            var role = identity != null ? identity.Role : CreatureRole.Herbivore;
            var spacing = role == CreatureRole.Predator ? 0.68f : 0.92f;
            var candidate = group != null
                ? group.FormationTarget(anchor, heading, spacing)
                : anchor;
            candidate = WorldBoundsState.ClampPlanar(candidate);
            candidate = WaterBody.ProjectOutsideWater(transform.position, candidate, 1.1f);
            candidate.y = transform.position.y;
            if (IsBedSafe(candidate)) return candidate;

            // Stable ring search: identical seeds use identical beds, while animals
            // still avoid occupied, wet, obstructed and steep contacts.
            var selector = StableSelector();
            for (var ring = 1; ring <= 3; ring++)
            {
                for (var step = 0; step < 8; step++)
                {
                    var angle = (selector * 37f + step * 45f + ring * 17f) * Mathf.Deg2Rad;
                    var offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle))
                        * (spacing * (ring + 0.75f));
                    var alternative = WorldBoundsState.ClampPlanar(candidate + offset);
                    alternative = WaterBody.ProjectOutsideWater(transform.position, alternative, 1.1f);
                    alternative.y = transform.position.y;
                    if (IsBedSafe(alternative)) return alternative;
                }
            }
            return candidate;
        }

        bool IsBedSafe(Vector3 candidate)
        {
            if (WaterBody.IsInsideAny(candidate, 1.05f)) return false;
            var obstacleMask = (1 << SimulationLayers.WorldStatic) | (1 << SimulationLayers.Decor);
            if (Physics.CheckSphere(candidate + Vector3.up * 0.95f, 0.34f, obstacleMask,
                QueryTriggerInteraction.Ignore)) return false;
            var count = Physics.OverlapSphereNonAlloc(candidate + Vector3.up * 0.45f, 0.72f,
                bedOverlapBuffer, SimulationLayers.CreatureMask, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var other = bedOverlapBuffer[i];
                if (other != null && other.transform != transform && !other.transform.IsChildOf(transform))
                    return false;
            }
            if (Physics.Raycast(candidate + Vector3.up * 2f, Vector3.down, out var hit, 4f,
                obstacleMask, QueryTriggerInteraction.Ignore) && Vector3.Angle(hit.normal, Vector3.up) > 18f)
                return false;
            return true;
        }

        bool TryBeginScheduledSleep(CreatureRole role, float hunger, float thirst)
        {
            if (dayNight == null || hunger >= 0.68f || thirst >= 0.58f || sleepPhase != SleepPhase.Awake) return false;
            var day = Mathf.Max(1, dayNight.DayNumber);
            if (sleepScheduleDay != day)
            {
                sleepScheduleDay = day;
                sleepScheduleMask = 0;
            }
            var groupKey = group != null ? group.GroupId : StableSelector();
            var sleepCohesionRadius = role == CreatureRole.Herbivore
                ? Mathf.Lerp(11f, 18f, group != null ? Mathf.Clamp01(group.GroupMemberCount / 16f) : 0f)
                : 8f;
            if (group != null && group.GroupMemberCount > 1
                && PlanarDistance(transform.position, group.GroupCenter) > sleepCohesionRadius)
                return false;
            var time = dayNight.NormalizedTimeOfDay;
            SleepBoutKind kind;
            float start;
            float latestStart;
            float duration;
            int mask;
            if (role == CreatureRole.Herbivore)
            {
                var dozeStart = PredationEcology.ScheduledHerbivoreDozeStartNormalized(groupKey, day);
                if ((sleepScheduleMask & 1) == 0 && time >= dozeStart && time <= 0.40f)
                {
                    kind = SleepBoutKind.DaytimeDoze;
                    start = dozeStart;
                    latestStart = 0.40f;
                    duration = PredationEcology.ScheduledHerbivoreDozeDurationSeconds(groupKey, day);
                    mask = 1;
                }
                else
                {
                    kind = SleepBoutKind.Circadian;
                    start = PredationEcology.ScheduledHerbivoreSleepStartNormalized(groupKey, day);
                    latestStart = 0.88f;
                    duration = PredationEcology.ScheduledHerbivoreSleepDurationSeconds(groupKey, day);
                    mask = 2;
                }
            }
            else
            {
                kind = SleepBoutKind.Circadian;
                start = PredationEcology.ScheduledSleepStartNormalized(groupKey, day);
                if (group != null)
                    start += Mathf.Repeat(group.FormationIndex * 0.53f, 1.5f)
                        / PredationEcology.SimulatedDaySeconds;
                latestStart = 0.43f;
                duration = PredationEcology.ScheduledSleepDurationSeconds(groupKey, day);
                mask = 1;
            }
            if (role == CreatureRole.Herbivore && group != null && group.GroupMemberCount >= 5)
            {
                var vigilantSlot = kind == SleepBoutKind.DaytimeDoze ? 0 : 1;
                if (group.FormationIndex % 5 == vigilantSlot && time >= start)
                {
                    // Rotate sentinels between bouts: the herd remains visually and
                    // ecologically vigilant without permanently denying one deer rest.
                    sleepScheduleMask |= mask;
                    return false;
                }
            }
            if ((sleepScheduleMask & mask) != 0 || time < start || time > latestStart) return false;
            sleepScheduleMask |= mask;
            BeginSleep(duration, kind);
            return true;
        }

        void ResolveGoal()
        {
            hasGoal = false;
            switch (Intent)
            {
                case AnimalIntentKind.Rest:
                    if (sleepPhase == SleepPhase.SeekingBed)
                    {
                        goal = bedPosition;
                        hasGoal = true;
                    }
                    break;
                case AnimalIntentKind.Drink:
                    if (!ResourceUsable(assignedResource, ResourceKind.Water))
                    {
                        ResourceReservationService.Shared.Release(ref resourceLease);
                        assignedResource = TryDistributedResource(ResourceKind.Water, out var selectedWater)
                            ? selectedWater
                            : null;
                        ReserveAssignedResource(ResourceKind.Water);
                        hasAssignedWaterAccess = false;
                    }
                    if (ResourceUsable(assignedResource, ResourceKind.Water))
                    {
                        ResourceReservationService.Shared.Renew(ref resourceLease, 8f);
                        if (!hasAssignedWaterAccess)
                        {
                            var provider = assignedResource as IWaterAccessProvider;
                            if (provider != null && provider.TryGetNearestAccessPoint(transform.position, out var access))
                            {
                                var radial = access - assignedResource.Position; radial.y = 0f;
                                // Formation indices restart in every herd. Stable creature IDs
                                // distribute all species across distinct shoreline slots.
                                var slot = Mathf.Abs(StableSelector()) % 13;
                                var roleOffset = identity != null && identity.Role == CreatureRole.Predator ? 52f : 0f;
                                var offsetAngle = (slot - 6) * 8f + roleOffset;
                                assignedWaterAccess = assignedResource.Position
                                    + Quaternion.Euler(0f, offsetAngle, 0f) * radial;
                            }
                            else assignedWaterAccess = assignedResource.Position;
                            hasAssignedWaterAccess = true;
                        }
                        goal = assignedWaterAccess;
                        hasGoal = true;
                    }
                    break;
                case AnimalIntentKind.Forage:
                    if (!ResourceUsable(assignedResource, ResourceKind.Plant))
                    {
                        ResourceReservationService.Shared.Release(ref resourceLease);
                        assignedResource = TryDistributedResource(ResourceKind.Plant, out var selectedFood) ? selectedFood : null;
                        ReserveAssignedResource(ResourceKind.Plant);
                    }
                    if (ResourceUsable(assignedResource, ResourceKind.Plant))
                    {
                        ResourceReservationService.Shared.Renew(ref resourceLease, 8f);
                        goal = assignedResource.Position;
                        hasGoal = true;
                    }
                    break;
                case AnimalIntentKind.Feed:
                    if (CarcassFood.TryFindNearest(
                            transform.position,
                            PredationEcology.CarcassSearchRange(Ratio(
                                vitals != null ? vitals.Hunger : 0f,
                                vitals != null ? vitals.MaxHunger : 1f)),
                            out var carcass,
                            out _))
                    {
                        goal = carcass.transform.position;
                        if (group != null)
                        {
                            var angle = (group.FormationIndex % 8) * 45f;
                            goal += Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 1.05f;
                        }
                        hasGoal = true;
                    }
                    break;
                case AnimalIntentKind.Flee:
                    if (HasThreat)
                    {
                        var away = transform.position - ThreatPosition; away.y = 0f;
                        if (away.sqrMagnitude < 0.001f) away = transform.forward;
                        goal = WorldBoundsState.ClampPlanar(transform.position + away.normalized * 14f); hasGoal = true;
                    }
                    break;
                case AnimalIntentKind.Stalk:
                case AnimalIntentKind.Chase:
                case AnimalIntentKind.Attack:
                    if (TryHuntTarget(PredationEcology.HuntSearchRange(
                            seasons != null ? seasons.Season : SeasonKind.Spring,
                            Ratio(vitals != null ? vitals.Hunger : 0f, vitals != null ? vitals.MaxHunger : 1f)), out var prey, out _))
                    {
                        goal = HuntFormationGoal(prey, Intent);
                        hasGoal = true;
                    }
                    break;
                case AnimalIntentKind.Regroup:
                    if (group != null)
                    {
                        if (ThreatResponse == ThreatResponseKind.Alert && HasThreat)
                        {
                            var away = transform.position - ThreatPosition;
                            away.y = 0f;
                            if (away.sqrMagnitude < 0.001f) away = transform.forward;
                            var cohesion = group.GroupCenter - transform.position;
                            cohesion.y = 0f;
                            goal = WorldBoundsState.ClampPlanar(
                                transform.position + away.normalized * 8f + cohesion * 0.25f);
                            hasGoal = true;
                        }
                        else
                        {
                            var anchor = group.IsGroupLeader ? group.GroupCenter : group.LeaderPosition;
                            goal = group.FormationTarget(anchor, group.GroupHeading); hasGoal = true;
                        }
                    }
                    break;
                case AnimalIntentKind.Reproduce:
                    var ownRole = identity != null ? identity.Role : CreatureRole.Herbivore;
                    if (TryDistributedRole(ownRole, out var mate, out _)) { goal = mate.position; hasGoal = true; }
                    break;
                case AnimalIntentKind.Migrate:
                    var destination = MigrationDestination();
                    goal = group != null
                        ? group.FormationTarget(destination, destination - transform.position, 1.35f)
                        : destination;
                    hasGoal = true;
                    break;
                case AnimalIntentKind.Patrol:
                    ResolvePatrolGoal();
                    break;
            }

            if (hasGoal) goal = WaterBody.ProjectOutsideWater(transform.position, goal, 0.35f);
        }

        bool ShouldMigrate()
        {
            return seasons != null && (seasons.Season == SeasonKind.Autumn || seasons.Season == SeasonKind.Winter)
                && PlanarDistance(transform.position, MigrationDestination()) > 8f;
        }

        void ResolvePatrolGoal()
        {
            var role = identity != null ? identity.Role : CreatureRole.Herbivore;
            if (postFeedRetreatSeconds > 0f)
            {
                // Return toward the home range after feeding rather than orbiting the
                // carcass or immediately selecting another prey animal.
                goal = WorldBoundsState.ClampPlanar(homeRangeReady ? homeRangeCenter : transform.position);
                hasGoal = PlanarDistance(transform.position, goal) > 1.5f;
                return;
            }

            if (patrolPauseSeconds > 0f)
            {
                hasGoal = false;
                return;
            }

            if (hasPatrolWaypoint && PlanarDistance(transform.position, patrolWaypoint) <= 1.35f)
            {
                hasPatrolWaypoint = false;
                var restBias = PatrolRestBias(role, dayNight != null ? dayNight.NormalizedTimeOfDay : 0f);
                var randomUnit = StableUnit(StableSelector(), patrolWaypointStep, 97);
                var basePause = role == CreatureRole.Herbivore
                    ? Mathf.Lerp(1.2f, 3.8f, randomUnit)
                    : Mathf.Lerp(1.8f, 5.2f, randomUnit);
                patrolPauseSeconds = basePause * Mathf.Lerp(1f, 2.6f, restBias);
                hasGoal = false;
                return;
            }

            if (!hasPatrolWaypoint)
            {
                patrolWaypointStep++;
                var center = homeRangeReady ? homeRangeCenter : transform.position;
                if (group != null && !group.IsGroupLeader)
                {
                    // Followers keep a loose social association without marching in a
                    // rigid formation. New waypoints are biased toward the local leader.
                    var socialWeight = role == CreatureRole.Herbivore ? 0.32f : 0.22f;
                    center = Vector3.Lerp(center, group.LeaderPosition, socialWeight);
                }

                var angle = StableUnit(StableSelector(), patrolWaypointStep, 17) * Mathf.PI * 2f;
                var radiusUnit = StableUnit(StableSelector(), patrolWaypointStep, 53);
                var restBias = PatrolRestBias(role, dayNight != null ? dayNight.NormalizedTimeOfDay : 0f);
                var minRadius = role == CreatureRole.Herbivore ? 3.5f : 7f;
                var maxRadius = role == CreatureRole.Herbivore ? 9.5f : 17f;
                var radius = Mathf.Lerp(minRadius, maxRadius, radiusUnit) * Mathf.Lerp(1f, 0.72f, restBias);
                patrolWaypoint = WorldBoundsState.ClampPlanar(
                    center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius);
                patrolWaypoint = WaterBody.ProjectOutsideWater(transform.position, patrolWaypoint, 0.35f);
                hasPatrolWaypoint = true;
            }

            goal = patrolWaypoint;
            hasGoal = true;
        }

        /// <summary>
        /// Herbivores are least active around solar noon and midnight; predators rest
        /// mostly around noon. This only changes pauses between home-range movements,
        /// so hunger, thirst, threats, and hunts still interrupt immediately.
        /// </summary>
        public static float PatrolRestBias(CreatureRole role, float normalizedTime)
        {
            normalizedTime = Mathf.Repeat(normalizedTime, 1f);
            var midday = Mathf.Clamp01(1f - CircularDistance01(normalizedTime, 0.25f) / 0.18f);
            if (role == CreatureRole.Predator) return midday;
            var midnight = Mathf.Clamp01(1f - CircularDistance01(normalizedTime, 0.75f) / 0.20f);
            return Mathf.Max(midday, midnight * 0.82f);
        }

        static float CircularDistance01(float first, float second)
        {
            var distance = Mathf.Abs(first - second);
            return Mathf.Min(distance, 1f - distance);
        }

        static float StableUnit(int creatureId, int step, int salt)
        {
            var value = Mathf.Sin((creatureId * 0.7548777f + step * 1.618034f + salt) * 12.9898f) * 43758.5453f;
            return value - Mathf.Floor(value);
        }

        Vector3 MigrationDestination()
        {
            if (seasons == null) return Vector3.zero;
            Vector3 destination;
            switch (seasons.Season)
            {
                case SeasonKind.Spring: destination = new Vector3(-15f, 0f, 25f); break;
                case SeasonKind.Summer: destination = new Vector3(-22f, 0f, -14f); break;
                case SeasonKind.Autumn: destination = new Vector3(24f, 0f, 9f); break;
                case SeasonKind.Winter: destination = new Vector3(-8f, 0f, 4f); break;
                default: destination = Vector3.zero; break;
            }
            if (group != null) destination += MigrationGroupOffset(group.GroupId, seasons.Season);
            return WorldBoundsState.ClampPlanar(destination);
        }

        public static Vector3 MigrationGroupOffset(int groupId, SeasonKind season)
        {
            var key = Mathf.Abs(groupId * 37 + (int)season * 11);
            var angle = (key % 360) * Mathf.Deg2Rad;
            var radius = 6f + (key % 3) * 3f;
            return new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
        }

        bool TryNearestResource(ResourceKind kind, out IResourceNode nearest)
        {
            nearest = null;
            if (resources == null) return false;
            var nodes = resources.Nodes;
            var best = float.MaxValue;
            for (var i = 0; i < nodes.Count; i++)
            {
                var node = nodes[i];
                if (node == null || node.Kind != kind || node.IsDepleted) continue;
                var distance = (node.Position - transform.position).sqrMagnitude;
                if (identity != null && identity.Role == CreatureRole.Herbivore)
                {
                    var predatorDistance = SocialGroupMember.DistanceToNearestRole(
                        node.Position, CreatureRole.Predator);
                    var carcassNearby = CarcassFood.TryFindNearest(node.Position, 12f, out _, out _);
                    distance += PredationEcology.ResourceRiskCost(predatorDistance, carcassNearby)
                        * PredationEcology.ResourceRiskWeight(ResourceNeedUrgency(kind));
                }
                if (distance < best) { best = distance; nearest = node; }
            }
            return nearest != null;
        }

        bool TryDistributedResource(ResourceKind kind, out IResourceNode selected)
        {
            selected = null;
            if (resources == null) return false;
            for (var i = 0; i < resourceCandidates.Length; i++)
            {
                resourceCandidates[i] = null;
                resourceCandidateDistances[i] = float.MaxValue;
            }
            var count = 0;
            var nodes = resources.Nodes;
            for (var i = 0; i < nodes.Count; i++)
            {
                var node = nodes[i];
                if (node == null || node.Kind != kind || node.IsDepleted) continue;
                var distance = (node.Position - transform.position).sqrMagnitude;
                var capacity = ResourceCapacity(kind);
                var occupancy = ResourceReservationService.Shared.Occupancy01(node, capacity);
                if (occupancy >= 1f) continue;
                distance += occupancy * occupancy * 196f;
                if (identity != null && identity.Role == CreatureRole.Herbivore)
                {
                    var predatorDistance = SocialGroupMember.DistanceToNearestRole(
                        node.Position, CreatureRole.Predator);
                    var carcassNearby = CarcassFood.TryFindNearest(node.Position, 12f, out _, out _);
                    distance += PredationEcology.ResourceRiskCost(predatorDistance, carcassNearby)
                        * PredationEcology.ResourceRiskWeight(ResourceNeedUrgency(kind));
                }
                var insert = Mathf.Min(count, resourceCandidates.Length - 1);
                while (insert > 0 && resourceCandidateDistances[insert - 1] > distance)
                {
                    if (insert < resourceCandidates.Length)
                    {
                        resourceCandidates[insert] = resourceCandidates[insert - 1];
                        resourceCandidateDistances[insert] = resourceCandidateDistances[insert - 1];
                    }
                    insert--;
                }
                if (insert < resourceCandidates.Length)
                {
                    resourceCandidates[insert] = node;
                    resourceCandidateDistances[insert] = distance;
                    count = Mathf.Min(resourceCandidates.Length, count + 1);
                }
            }
            if (count == 0) return false;
            // Stay local enough to survive while still spreading a herd across several
            // nodes. Selecting from all 24 candidates caused cross-biome commutes.
            var criticalNeed = ResourceNeedUrgency(kind) >= 0.75f;
            var localCount = criticalNeed
                ? 1
                : Mathf.Min(count, kind == ResourceKind.Water ? 3 : 6);
            selected = resourceCandidates[Mathf.Abs(StableSelector()) % localCount];
            return selected != null;
        }

        bool CanEnterAttackSlot()
        {
            if (group == null || group.GroupMemberCount <= 2) return true;
            return group.FormationIndex % 4 <= 2;
        }

        Vector3 HuntFormationGoal(Transform prey, AnimalIntentKind intent)
        {
            var slot = group != null ? group.FormationIndex % 4 : Mathf.Abs(StableSelector()) % 4;
            var forward = prey.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f) forward = transform.forward;
            forward.Normalize();
            var side = Vector3.Cross(Vector3.up, forward).normalized;
            var lateral = 0f;
            var trailing = 0f;
            if (intent == AnimalIntentKind.Stalk)
            {
                if (slot == 0) trailing = 3.8f;
                else if (slot == 1) { lateral = -3.4f; trailing = 2.3f; }
                else if (slot == 2) { lateral = 3.4f; trailing = 2.3f; }
                else trailing = 5.2f;
            }
            else if (intent == AnimalIntentKind.Chase)
            {
                if (slot == 0) trailing = 0.65f;
                else if (slot == 1) { lateral = -1.45f; trailing = 0.25f; }
                else if (slot == 2) { lateral = 1.45f; trailing = 0.25f; }
                else trailing = 2.1f;
            }
            else
            {
                lateral = slot == 1 ? -0.58f : slot == 2 ? 0.58f : 0f;
                trailing = slot == 3 ? 1.8f : 0.15f;
            }
            return prey.position + side * lateral - forward * trailing;
        }

        void ReserveAssignedResource(ResourceKind kind)
        {
            if (!ResourceUsable(assignedResource, kind)) return;
            if (!ResourceReservationService.Shared.TryAcquire(
                    assignedResource,
                    StableSelector(),
                    ResourceCapacity(kind),
                    8f,
                    out resourceLease))
            {
                assignedResource = null;
                hasAssignedWaterAccess = false;
            }
        }

        static int ResourceCapacity(ResourceKind kind) => kind == ResourceKind.Water ? 8 : 3;

        float ResourceNeedUrgency(ResourceKind kind)
        {
            if (vitals == null) return 0f;
            return kind == ResourceKind.Water
                ? Ratio(vitals.Thirst, vitals.MaxThirst)
                : Ratio(vitals.Hunger, vitals.MaxHunger);
        }

        static bool ResourceUsable(IResourceNode resource, ResourceKind kind)
        {
            if (resource == null) return false;
            var unityObject = resource as Object;
            if (!ReferenceEquals(unityObject, null) && unityObject == null) return false;
            return resource.Kind == kind && !resource.IsDepleted;
        }

        bool TryDistributedRole(CreatureRole role, out Transform target, out float distance)
        {
            var selector = group != null ? group.FormationIndex : StableSelector();
            return SocialGroupMember.TryFindDistributedRole(transform, identity, role, selector, 6, out target, out distance);
        }

        bool TryHuntTarget(float maximumRange, out Transform target, out float distance)
        {
            if (HuntTargetUsable(huntTarget))
            {
                distance = PlanarDistance(transform.position, huntTarget.position);
                if (distance <= maximumRange)
                {
                    target = huntTarget;
                    return true;
                }
            }

            huntTarget = null;
            if (group != null && SocialGroupMember.TryGetPackHuntTarget(group.GroupId, out var packTarget))
            {
                var packDistance = PlanarDistance(transform.position, packTarget.position);
                if (packDistance <= maximumRange * 1.25f)
                {
                    huntTarget = packTarget;
                    target = packTarget;
                    distance = packDistance;
                    return true;
                }
            }
            var selector = group != null ? group.GroupId : StableSelector();
            if (SocialGroupMember.TryFindVulnerableHerbivore(
                transform,
                identity,
                maximumRange,
                selector,
                out target,
                out distance))
            {
                huntTarget = target;
                if (group != null) SocialGroupMember.SetPackHuntTarget(group.GroupId, target);
                return true;
            }
            return false;
        }

        void UpdateHuntProgress(float deltaTime)
        {
            if (!HuntTargetUsable(huntTarget))
            {
                huntNoProgressSeconds += Mathf.Max(0f, deltaTime);
                lastHuntTargetDistance = float.MaxValue;
                return;
            }

            var distance = PlanarDistance(transform.position, huntTarget.position);
            if (lastHuntTargetDistance < float.MaxValue && distance < lastHuntTargetDistance - 0.04f)
                huntNoProgressSeconds = Mathf.Max(0f, huntNoProgressSeconds - deltaTime * 2f);
            else
                huntNoProgressSeconds += Mathf.Max(0f, deltaTime);
            lastHuntTargetDistance = distance;
        }

        static bool HuntTargetUsable(Transform target)
        {
            if (target == null || !target.gameObject.activeInHierarchy) return false;
            var targetIdentity = target.GetComponent<CreatureIdentity>();
            var targetVitals = target.GetComponent<CreatureVitals>();
            return targetIdentity != null
                && targetIdentity.Role == CreatureRole.Herbivore
                && targetVitals != null
                && targetVitals.IsAlive;
        }

        int StableSelector() => identity != null && identity.Id.Value != 0
            ? identity.Id.Value
            : 1;

        bool TryNearestRole(CreatureRole role, out Transform nearest, out float distance)
        {
            nearest = null; distance = float.MaxValue;
            return SocialGroupMember.TryFindNearestRole(transform, identity, role, out nearest, out distance);
        }

        void UpdateThreatAssessment()
        {
            currentThreatDistance = float.MaxValue;
            currentThreatActive = false;
            if (identity == null || identity.Role != CreatureRole.Herbivore) return;
            if (!SocialGroupMember.TryFindHighestRiskPredator(
                    transform,
                    identity,
                    out var selected,
                    out var distance,
                    out var activelyHunting,
                    out var approaching))
            {
                threatTarget = null;
                return;
            }

            var response = PredationEcology.ClassifyThreat(distance, activelyHunting, approaching);
            if (response == ThreatResponseKind.Flee)
            {
                threatTarget = selected;
                rememberedThreatPosition = selected.position;
                currentThreatDistance = distance;
                currentThreatActive = activelyHunting;
                fleeMemorySeconds = Mathf.Max(fleeMemorySeconds, 5f);
                alertMemorySeconds = Mathf.Max(alertMemorySeconds, 9f);
            }
            else if (response == ThreatResponseKind.Alert)
            {
                threatTarget = selected;
                rememberedThreatPosition = selected.position;
                currentThreatDistance = distance;
                currentThreatActive = activelyHunting;
                alertMemorySeconds = Mathf.Max(alertMemorySeconds, 5f);
            }
            else
            {
                threatTarget = null;
            }
        }

        static bool IsUrgent(AnimalIntentKind value) => value == AnimalIntentKind.Flee || value == AnimalIntentKind.Drink || value == AnimalIntentKind.Attack;
        bool IsCriticalNeedIntent(AnimalIntentKind value)
        {
            if (vitals == null) return false;
            if (value == AnimalIntentKind.Drink)
                return Ratio(vitals.Thirst, vitals.MaxThirst) >= 0.75f;
            if (value == AnimalIntentKind.Forage || value == AnimalIntentKind.Feed)
                return Ratio(vitals.Hunger, vitals.MaxHunger) >= 0.78f;
            return false;
        }
        static bool IsHuntIntent(AnimalIntentKind value) => value == AnimalIntentKind.Stalk
            || value == AnimalIntentKind.Chase
            || value == AnimalIntentKind.Attack;
        static float ArrivalRadius(AnimalIntentKind intent)
        {
            switch (intent)
            {
                case AnimalIntentKind.Forage:
                case AnimalIntentKind.Feed:
                case AnimalIntentKind.Reproduce:
                    return 1.8f;
                case AnimalIntentKind.Drink:
                    return 1.85f;
                case AnimalIntentKind.Attack:
                    return 1.45f;
                case AnimalIntentKind.Migrate:
                case AnimalIntentKind.Regroup:
                    return 0.8f;
                default:
                    return 0.35f;
            }
        }

        public static float ArrivalSpeed01(float distance, float arrivalRadius) =>
            Mathf.Clamp01((Mathf.Max(0f, distance) - Mathf.Max(0f, arrivalRadius)) / 1.6f);

        static bool WaterBodyContains(Vector3 position)
        {
            return WaterBody.IsInsideAny(position);
        }
        static float Ratio(float value, float max) => max > 0f ? Mathf.Clamp01(value / max) : 0f;
        static float PlanarDistance(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }
    }
}

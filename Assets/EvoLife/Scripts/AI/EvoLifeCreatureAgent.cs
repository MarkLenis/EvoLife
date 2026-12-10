#if EVOLIFE_MLAGENTS
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using Unity.MLAgents.Sensors;
using Unity.InferenceEngine;
#endif
using UnityEngine;
using EvoLife.Creatures;
using EvoLife.Environment;
using EvoLife.Genetics;

namespace EvoLife.AI
{
    /// <summary>
    /// ML-Agents Agent bridge for one EvoLife creature.
    /// Reads observations, applies CreatureActionSchema v2 through <see cref="IActionExecutor"/>
    /// (local locomotion plus discrete interaction), and scores rewards through
    /// <see cref="IEpisodeRewardCalculator"/>. Does not own vitals or genetics.
    /// </summary>
#if EVOLIFE_MLAGENTS
    [RequireComponent(typeof(BehaviorParameters))]
    public sealed class EvoLifeCreatureAgent : Agent
#else
    public sealed class EvoLifeCreatureAgent : MonoBehaviour
#endif
    {
        [SerializeField] CreatureVitals vitals;
        [SerializeField] CreatureIdentity identity;
        [SerializeField] CreatureGenome genome;
        [SerializeField] CreatureCapabilityMotor motor;
        [SerializeField] PlanarMoveActionExecutor actionExecutor;
        [SerializeField] ResourceRegistry resourceRegistry;
        [SerializeField] TrainingRewardSettings rewardSettings = new TrainingRewardSettings();
        [SerializeField] int maxEpisodeSteps = 5000;
        [Tooltip("Experimental: move this creature back to its spawn pose when an episode begins. Does not reset the ecosystem.")]
        [SerializeField] bool resetLocalPoseOnEpisodeBegin;
        [Tooltip("Experimental: reinitialize this creature's vitals on episode begin. Does not reset the ecosystem.")]
        [SerializeField] bool reinitializeVitalsOnEpisodeBegin;

        IObservationSource observations;
        IEpisodeRewardCalculator rewards;
        IActionExecutor executor;
        float[] observationBuffer = new float[CreatureObservationSchema.Size];
        readonly float[] actionBuffer = new float[CreatureActionSchema.ContinuousCount];
        bool controlEnabled;
        bool episodeClosing;
        Vector3 episodeStartPosition;
        Quaternion episodeStartRotation;
        bool startPoseCaptured;
        float lastCompletedEpisodeReturn;
        int completedEpisodeCount;
        bool hasCompletedEpisodeReturn;
        EcologicalIntentController ecologicalIntent;
        SocialGroupMember socialGroup;
        float previousGoalDistance;
        float previousTurn;
        bool hasGoalDistance;
        float previousThreatDistance;
        bool hasThreatDistance;
        bool migrationArrivalRewarded;
        Common.AnimalIntentKind previousIntent;
        float huntNoProgressSeconds;
        float safeHoldSeconds;
        float postFleeRecoverySeconds;
        float previousGroupDistance;
        bool hasPreviousGroupDistance;
        bool escapeCompletionRewarded;
        bool predatorFeedRewarded;
        [SerializeField] bool deterministicHeuristic;
        [SerializeField, HideInInspector] int configuredObservationSize;
        ScriptedBaselinePolicy heuristicPolicy;
        HeuristicRecordingExecutor heuristicRecorder;

        public string BehaviorName => MlAgentsBehaviorNames.ForRole(
            identity != null ? identity.Role : CreatureRoleOrDefault());

        public int ObservationSize => configuredObservationSize > 0
            ? configuredObservationSize
            : observations != null
                ? observations.ObservationSize
                : CreatureObservationSchema.Size;

        public int ActionSize => CreatureActionSchema.ContinuousCount;

        public int DiscreteBranchSize => CreatureActionSchema.InteractionBranchSize;

        public int DiscreteBranchCount => CreatureActionSchema.DiscreteBranchCount;

        public bool ControlEnabled => controlEnabled;

        public TrainingRewardSettings RewardSettings => rewardSettings;

#if EVOLIFE_MLAGENTS
        public bool HasEpisodeReturn => true;

        public float EpisodeReturn => GetCumulativeReward();
#else
        public bool HasEpisodeReturn => hasCompletedEpisodeReturn;

        public float EpisodeReturn => lastCompletedEpisodeReturn;
#endif

        public int CompletedEpisodeCount => completedEpisodeCount;
        public string ConfiguredModelId { get; private set; } = "";

        public bool TryCopyLastObservations(float[] destination)
        {
            if (destination == null || destination.Length < observationBuffer.Length)
            {
                return false;
            }

            for (var i = 0; i < observationBuffer.Length; i++)
            {
                destination[i] = observationBuffer[i];
            }

            return true;
        }

        public void Bind(
            IObservationSource observationSource,
            IEpisodeRewardCalculator rewardCalculator,
            IActionExecutor actionExecutorBinding,
            CreatureVitals creatureVitals)
        {
            observations = observationSource;
            if (observationSource != null)
            {
                configuredObservationSize = observationSource.ObservationSize;
            }
            observationBuffer = new float[ObservationSize];
            rewards = rewardCalculator;
            executor = actionExecutorBinding;
            if (creatureVitals != null)
            {
                vitals = creatureVitals;
            }
#if EVOLIFE_MLAGENTS
            // The selected schema is supplied by CreatureBrain after components
            // awaken. Keep ML-Agents' advertised contract synchronized with the
            // bound source; otherwise a v3 source can still advertise v2's 31
            // values and the Python communicator rejects its 72-value payload.
            ApplyBehaviorConfiguration();
#endif
        }

        /// <summary>
        /// Sets the ML-Agents contract before the GameObject becomes active. The
        /// value is serialized onto runtime templates so cloned Agents advertise
        /// the selected schema during their very first LazyInitialize call.
        /// </summary>
        public void SetObservationContractSize(int size)
        {
            configuredObservationSize = Mathf.Max(1, size);
            observationBuffer = new float[ObservationSize];
#if EVOLIFE_MLAGENTS
            ApplyBehaviorConfiguration();
#endif
        }

        public void SetControlEnabled(bool enabled)
        {
            controlEnabled = enabled;
            this.enabled = enabled;

#if EVOLIFE_MLAGENTS
            var requester = GetComponent<DecisionRequester>();
            if (requester == null && enabled)
            {
                requester = gameObject.AddComponent<DecisionRequester>();
                requester.DecisionPeriod = 5;
                requester.TakeActionsBetweenDecisions = true;
            }

            if (requester != null)
            {
                requester.enabled = enabled;
            }
#endif
        }

        public void SetDeterministicHeuristic(bool enabled) => deterministicHeuristic = enabled;

#if EVOLIFE_MLAGENTS
        /// <summary>Assigns the standalone model before Agent initialization.</summary>
        public void ConfigureInference(
            ModelAsset model,
            string modelId,
            InferenceDevice inferenceDevice = InferenceDevice.Default,
            int decisionPeriod = 5,
            int decisionStep = 0)
        {
            if (model == null) throw new System.ArgumentNullException(nameof(model));
            var parameters = GetComponent<BehaviorParameters>();
            if (parameters == null) throw new System.InvalidOperationException("BehaviorParameters is required.");
            var requester = GetComponent<DecisionRequester>();
            if (requester == null)
            {
                requester = gameObject.AddComponent<DecisionRequester>();
            }
            requester.DecisionPeriod = Mathf.Clamp(decisionPeriod, 1, 20);
            requester.DecisionStep = Mathf.Clamp(decisionStep, 0, requester.DecisionPeriod - 1);
            requester.TakeActionsBetweenDecisions = true;
            ApplyBehaviorConfiguration();
            // Inactive authoring/training templates have not run Agent.OnEnable yet,
            // so SetModel cannot be used because its internal policy factory is null.
            // Populate BehaviorParameters directly in that case; LazyInitialize will
            // create the inference policy when the spawned clone becomes active.
            if (isActiveAndEnabled)
            {
                SetModel(BehaviorName, model, inferenceDevice);
                parameters.BehaviorType = BehaviorType.InferenceOnly;
            }
            else
            {
                parameters.Model = model;
                parameters.InferenceDevice = inferenceDevice;
                parameters.BehaviorName = BehaviorName;
                parameters.BehaviorType = BehaviorType.InferenceOnly;
            }
            ConfiguredModelId = string.IsNullOrWhiteSpace(modelId) ? model.name : modelId;
            controlEnabled = true;
        }
#endif

#if EVOLIFE_MLAGENTS
        protected override void Awake()
#else
        void Awake()
#endif
        {
#if EVOLIFE_MLAGENTS
            base.Awake();
#endif
            CaptureStartPose();
            EnsureBindings();
            EnsureObservationBufferSize();
#if EVOLIFE_MLAGENTS
            // Agent.LazyInitialize creates actuators and the policy before invoking
            // Agent.Initialize, so the behavior contract must already exist in Awake.
            ApplyBehaviorConfiguration();
#endif
        }

#if EVOLIFE_MLAGENTS
        public override void Initialize()
        {
            EnsureBindings();
            ApplyBehaviorConfiguration();
            MaxStep = Mathf.Max(0, maxEpisodeSteps);

            if (vitals != null)
            {
                vitals.Died -= OnCreatureDied;
                vitals.Died += OnCreatureDied;
            }
        }

        public override void OnEpisodeBegin()
        {
            episodeClosing = false;
            rewards?.OnEpisodeBegin();
            hasGoalDistance = false;
            hasThreatDistance = false;
            migrationArrivalRewarded = false;
            previousIntent = ecologicalIntent != null ? ecologicalIntent.Intent : Common.AnimalIntentKind.Patrol;
            previousTurn = 0f;
            huntNoProgressSeconds = 0f;
            safeHoldSeconds = 0f;
            postFleeRecoverySeconds = 0f;
            hasPreviousGroupDistance = false;
            escapeCompletionRewarded = false;
            predatorFeedRewarded = false;
            if (resetLocalPoseOnEpisodeBegin && startPoseCaptured)
            {
                transform.SetPositionAndRotation(episodeStartPosition, episodeStartRotation);
            }

            if (reinitializeVitalsOnEpisodeBegin && vitals != null)
            {
                vitals.Reinitialize();
                if (motor != null && genome != null)
                {
                    motor.ApplyPhenotype(genome);
                }
            }
        }

        public override void CollectObservations(VectorSensor sensor)
        {
            EnsureBindings();
            EnsureObservationBufferSize();
            for (var i = 0; i < observationBuffer.Length; i++)
            {
                observationBuffer[i] = 0f;
            }

            observations?.WriteObservations(observationBuffer);
            for (var i = 0; i < ObservationSize; i++)
            {
                sensor.AddObservation(observationBuffer[i]);
            }
        }

        public override void OnActionReceived(ActionBuffers actions)
        {
            if (!controlEnabled || episodeClosing)
            {
                return;
            }

            EnsureBindings();
            actionBuffer[CreatureActionSchema.IndexForward] = 0f;
            actionBuffer[CreatureActionSchema.IndexTurn] = 0f;
            actionBuffer[CreatureActionSchema.IndexSprintOrEffort] = 0f;
            var continuous = actions.ContinuousActions;
            if (continuous.Length >= CreatureActionSchema.ContinuousCount)
            {
                actionBuffer[CreatureActionSchema.IndexForward] = continuous[CreatureActionSchema.IndexForward];
                actionBuffer[CreatureActionSchema.IndexTurn] = continuous[CreatureActionSchema.IndexTurn];
                actionBuffer[CreatureActionSchema.IndexSprintOrEffort] =
                    continuous[CreatureActionSchema.IndexSprintOrEffort];
            }

            var interaction = CreatureActionSchema.InteractionNone;
            var discrete = actions.DiscreteActions;
            if (discrete.Length > 0)
            {
                interaction = discrete[0];
            }

            CreatureActionSchema.ClampTo(actionBuffer, actionBuffer);
            interaction = CreatureActionSchema.ClampInteraction(interaction);
            executor?.ApplyActions(actionBuffer, interaction);

            var signal = rewards != null
                ? rewards.Evaluate(vitals)
                : RewardSignal.None;
            var interactionReward = actionExecutor != null
                ? rewardSettings.InteractionReward(
                    actionExecutor.LastInteraction,
                    actionExecutor.LastInteractionSucceeded,
                    actionExecutor.LastInteractionKilledTarget)
                : 0f;
            var currentIntent = ecologicalIntent != null
                ? ecologicalIntent.Intent
                : Common.AnimalIntentKind.Patrol;
            if (identity != null && identity.Role == Common.CreatureRole.Predator
                && currentIntent == Common.AnimalIntentKind.Feed
                && actionExecutor != null
                && actionExecutor.LastInteraction == CreatureActionSchema.InteractionEat
                && actionExecutor.LastInteractionSucceeded
                && !predatorFeedRewarded)
            {
                interactionReward += rewardSettings.FirstCarcassFeedReward;
                predatorFeedRewarded = true;
            }
            if (currentIntent != Common.AnimalIntentKind.Feed) predatorFeedRewarded = false;
            var denseReward = Mathf.Clamp(
                signal.Reward + MovementShapingReward(),
                -rewardSettings.DenseRewardCapPerDecision,
                rewardSettings.DenseRewardCapPerDecision);
            AddReward(denseReward + interactionReward);

            if (signal.TerminateEpisode || (vitals != null && !vitals.IsAlive))
            {
                CloseEpisode();
            }
        }

        public override void Heuristic(in ActionBuffers actionsOut)
        {
            var continuous = actionsOut.ContinuousActions;
            if (deterministicHeuristic)
            {
                EnsureBindings();
                if (heuristicPolicy == null)
                {
                    heuristicPolicy = new ScriptedBaselinePolicy(
                        ScriptedBaselineSettings.ForRole(identity != null ? identity.Role : CreatureRoleOrDefault()),
                        identity != null ? identity.Role : CreatureRoleOrDefault(),
                        identity != null ? identity.Id.Value : 1);
                    heuristicRecorder = new HeuristicRecordingExecutor();
                }
                heuristicPolicy.Step(observations, heuristicRecorder, null, vitals);
                ecologicalIntent?.FilterActions(heuristicRecorder.Actions, ref heuristicRecorder.Interaction);
                for (var i = 0; i < CreatureActionSchema.ContinuousCount && i < continuous.Length; i++)
                    continuous[i] = heuristicRecorder.Actions[i];
                var demoDiscrete = actionsOut.DiscreteActions;
                if (demoDiscrete.Length > 0) demoDiscrete[0] = heuristicRecorder.Interaction;
                return;
            }
            if (continuous.Length >= CreatureActionSchema.ContinuousCount)
            {
                continuous[CreatureActionSchema.IndexForward] = Input.GetAxisRaw("Vertical");
                continuous[CreatureActionSchema.IndexTurn] = Input.GetAxisRaw("Horizontal");
                continuous[CreatureActionSchema.IndexSprintOrEffort] = Input.GetKey(KeyCode.LeftShift) ? 1f : 0f;
            }

            var discrete = actionsOut.DiscreteActions;
            if (discrete.Length > 0)
            {
                discrete[0] = CreatureActionSchema.InteractionNone;
            }
        }

        void OnDestroy()
        {
            if (vitals != null)
            {
                vitals.Died -= OnCreatureDied;
            }
        }

        void OnCreatureDied(CreatureDiedEventArgs _)
        {
            if (!controlEnabled || !isActiveAndEnabled || episodeClosing)
            {
                return;
            }

            var signal = rewards != null
                ? rewards.Evaluate(vitals)
                : new RewardSignal(rewardSettings != null ? rewardSettings.DeathPenalty : -1f, true);
            AddReward(signal.Reward);
            CloseEpisode();
        }

        void CloseEpisode()
        {
            if (episodeClosing)
            {
                return;
            }

            episodeClosing = true;
#if EVOLIFE_MLAGENTS
            lastCompletedEpisodeReturn = GetCumulativeReward();
            hasCompletedEpisodeReturn = true;
            completedEpisodeCount++;
            EndEpisode();
#endif
        }

        void ApplyBehaviorConfiguration()
        {
            var parameters = GetComponent<BehaviorParameters>();
            if (parameters == null)
            {
                return;
            }

            parameters.BehaviorName = MlAgentsBehaviorNames.ForRole(
                identity != null ? identity.Role : CreatureRoleOrDefault());
            parameters.BrainParameters.VectorObservationSize = ObservationSize;
            parameters.BrainParameters.NumStackedVectorObservations = 1;
            parameters.BrainParameters.ActionSpec = new ActionSpec(
                CreatureActionSchema.ContinuousCount,
                new[] { CreatureActionSchema.InteractionBranchSize });
        }
#endif

        void CaptureStartPose()
        {
            episodeStartPosition = transform.position;
            episodeStartRotation = transform.rotation;
            startPoseCaptured = true;
        }

        void EnsureBindings()
        {
            if (vitals == null)
            {
                vitals = GetComponent<CreatureVitals>();
            }

            if (identity == null)
            {
                identity = GetComponent<CreatureIdentity>();
            }

            if (genome == null)
            {
                genome = GetComponent<CreatureGenome>();
            }

            if (motor == null)
            {
                motor = GetComponent<CreatureCapabilityMotor>();
            }

            if (actionExecutor == null)
            {
                actionExecutor = GetComponent<PlanarMoveActionExecutor>();
            }

            if (ecologicalIntent == null)
            {
                ecologicalIntent = GetComponent<EcologicalIntentController>();
            }

            if (socialGroup == null)
            {
                socialGroup = GetComponent<SocialGroupMember>();
            }

            if (executor == null)
            {
                executor = actionExecutor;
            }

            if (rewards == null)
            {
                rewards = new TrainingRewardCalculator(rewardSettings);
            }

            if (observations == null)
            {
                if (resourceRegistry == null)
                {
                    resourceRegistry = FindObjectOfType<ResourceRegistry>();
                }

                observations = CreatureObservationFactory.Create(
                    vitals,
                    identity,
                    genome,
                    motor,
                    transform,
                    resourceRegistry);
            }
        }

        static Common.CreatureRole CreatureRoleOrDefault() => Common.CreatureRole.Herbivore;

        sealed class HeuristicRecordingExecutor : IActionExecutor
        {
            public readonly float[] Actions = new float[CreatureActionSchema.ContinuousCount];
            public int Interaction;
            public int ActionSize => CreatureActionSchema.ContinuousCount;
            public void ApplyActions(float[] actions) => ApplyActions(actions, CreatureActionSchema.InteractionNone);
            public void ApplyActions(float[] actions, int interaction)
            {
                CreatureActionSchema.ClampTo(actions, Actions);
                Interaction = CreatureActionSchema.ClampInteraction(interaction);
            }
        }

        void EnsureObservationBufferSize()
        {
            if (observationBuffer == null || observationBuffer.Length != ObservationSize)
            {
                observationBuffer = new float[ObservationSize];
            }
        }

        float MovementShapingReward()
        {
            var reward = 0f;
            var currentIntent = ecologicalIntent != null ? ecologicalIntent.Intent : Common.AnimalIntentKind.Patrol;
            if (ecologicalIntent != null && ecologicalIntent.HasGoal)
            {
                var distance = ecologicalIntent.RemainingDistance;
                if (hasGoalDistance)
                {
                    var progress = Mathf.Clamp(previousGoalDistance - distance, -1f, 1f);
                    var scale = currentIntent == Common.AnimalIntentKind.Stalk
                        ? rewardSettings.StalkProgressScale
                        : currentIntent == Common.AnimalIntentKind.Chase
                            ? rewardSettings.ChaseProgressScale
                            : rewardSettings.GoalProgressScale;
                    reward += progress * scale;
                    if ((currentIntent == Common.AnimalIntentKind.Stalk || currentIntent == Common.AnimalIntentKind.Chase)
                        && progress <= 0.01f)
                        huntNoProgressSeconds += 0.1f;
                    else if (progress > 0.01f) huntNoProgressSeconds = 0f;
                }
                previousGoalDistance = distance;
                hasGoalDistance = true;
            }
            else hasGoalDistance = false;

            if (WaterBody.IsInsideAny(transform.position, 0.25f)) reward -= rewardSettings.WaterViolationPenalty;
            if (actionExecutor != null && actionExecutor.IsStuck) reward -= rewardSettings.StuckPenalty;
            reward -= Mathf.Abs(actionBuffer[CreatureActionSchema.IndexTurn] - previousTurn) * rewardSettings.SteeringJitterScale;
            previousTurn = actionBuffer[CreatureActionSchema.IndexTurn];

            if (socialGroup != null && socialGroup.NearestMemberDistance < float.MaxValue)
            {
                var spacing = socialGroup.NearestMemberDistance;
                if (spacing >= socialGroup.PreferredSpacing * 0.8f && spacing <= socialGroup.PreferredSpacing * 2.1f)
                    reward += rewardSettings.HealthySpacingReward;
                else if (spacing < socialGroup.PreferredSpacing * 0.55f)
                    reward -= (1f - spacing / Mathf.Max(0.1f, socialGroup.PreferredSpacing * 0.55f))
                        * rewardSettings.CrowdingPenalty;
            }

            if (currentIntent == Common.AnimalIntentKind.Flee && identity != null
                && SocialGroupMember.TryFindNearestRole(transform, identity, Common.CreatureRole.Predator, out _, out var threatDistance))
            {
                if (hasThreatDistance)
                    reward += Mathf.Clamp(threatDistance - previousThreatDistance, -1f, 1f) * rewardSettings.FleeProgressScale;
                if (threatDistance >= PredationEcology.ActiveFleeDistance)
                {
                    safeHoldSeconds += 0.1f;
                    if (!escapeCompletionRewarded && safeHoldSeconds >= 2f)
                    {
                        reward += rewardSettings.EscapeCompletionReward;
                        escapeCompletionRewarded = true;
                    }
                }
                else safeHoldSeconds = 0f;
                previousThreatDistance = threatDistance;
                hasThreatDistance = true;

                // Teach the raw tactical policy to choose an escape heading itself.
                // This is evaluated before planner arbitration and therefore reduces,
                // rather than rewards reliance on the deterministic safety override.
                if (ecologicalIntent != null && ecologicalIntent.HasThreat)
                {
                    var away = transform.position - ecologicalIntent.ThreatPosition;
                    away.y = 0f;
                    if (away.sqrMagnitude > 0.001f)
                    {
                        var proposedHeading = Quaternion.AngleAxis(
                            actionBuffer[CreatureActionSchema.IndexTurn] * 70f,
                            Vector3.up) * transform.forward;
                        var alignment = Mathf.Clamp01(Vector3.Dot(proposedHeading.normalized, away.normalized));
                        reward += alignment
                            * Mathf.Clamp01(actionBuffer[CreatureActionSchema.IndexForward])
                            * rewardSettings.EscapeHeadingReward;
                    }
                }
                if (threatDistance < PredationEcology.HardSafetyDistance)
                {
                    var pressure = 1f - Mathf.Clamp01(threatDistance / PredationEcology.HardSafetyDistance);
                    reward -= pressure * rewardSettings.HardSafetyPenalty;
                }
            }
            else
            {
                hasThreatDistance = false;
                safeHoldSeconds = 0f;
            }

            if (previousIntent == Common.AnimalIntentKind.Flee && currentIntent != Common.AnimalIntentKind.Flee)
            {
                postFleeRecoverySeconds = 18f;
                reward += rewardSettings.FleeRecoveryReward;
            }
            if (postFleeRecoverySeconds > 0f)
            {
                postFleeRecoverySeconds = Mathf.Max(0f, postFleeRecoverySeconds - 0.1f);
                if (socialGroup != null)
                {
                    var groupDistance = Vector3.Distance(transform.position, socialGroup.GroupCenter);
                    if (hasPreviousGroupDistance)
                        reward += Mathf.Clamp(previousGroupDistance - groupDistance, -1f, 1f)
                            * rewardSettings.HerdRejoinProgressScale;
                    previousGroupDistance = groupDistance;
                    hasPreviousGroupDistance = true;
                }
            }
            else hasPreviousGroupDistance = false;

            if (currentIntent == Common.AnimalIntentKind.Migrate && ecologicalIntent != null)
            {
                if (!migrationArrivalRewarded && ecologicalIntent.RemainingDistance <= 2.5f)
                {
                    reward += rewardSettings.MigrationArrivalReward;
                    migrationArrivalRewarded = true;
                }
            }
            else migrationArrivalRewarded = false;

            if (identity != null && identity.Role == Common.CreatureRole.Predator)
            {
                var validHuntTransition = previousIntent == Common.AnimalIntentKind.Stalk && currentIntent == Common.AnimalIntentKind.Chase
                    || previousIntent == Common.AnimalIntentKind.Chase && currentIntent == Common.AnimalIntentKind.Attack
                    || previousIntent == Common.AnimalIntentKind.Attack && currentIntent == Common.AnimalIntentKind.Feed;
                if (validHuntTransition) reward += rewardSettings.HuntPhaseTransitionReward;
                if (currentIntent == Common.AnimalIntentKind.Chase)
                {
                    reward -= Mathf.Max(0f, actionBuffer[CreatureActionSchema.IndexSprintOrEffort])
                        * rewardSettings.ChaseEffortPenalty;
                    if (huntNoProgressSeconds >= 2f) reward -= rewardSettings.ChaseNoProgressPenalty;
                }
                else if (currentIntent != Common.AnimalIntentKind.Stalk) huntNoProgressSeconds = 0f;

                if ((currentIntent == Common.AnimalIntentKind.Stalk
                        || currentIntent == Common.AnimalIntentKind.Chase
                        || currentIntent == Common.AnimalIntentKind.Attack)
                    && ecologicalIntent != null && ecologicalIntent.HasGoal)
                {
                    // Reward the policy's raw proposal, before planner arbitration, for
                    // choosing the target-relative heading and forward movement itself.
                    var toGoal = ecologicalIntent.GoalPosition - transform.position;
                    toGoal.y = 0f;
                    if (toGoal.sqrMagnitude > 0.001f)
                    {
                        var proposedHeading = Quaternion.AngleAxis(
                            actionBuffer[CreatureActionSchema.IndexTurn] * 70f,
                            Vector3.up) * transform.forward;
                        var alignment = Mathf.Clamp01(Vector3.Dot(
                            proposedHeading.normalized,
                            toGoal.normalized));
                        reward += alignment
                            * Mathf.Clamp01(actionBuffer[CreatureActionSchema.IndexForward])
                            * rewardSettings.HuntHeadingReward;
                    }

                    if (actionExecutor != null
                        && actionExecutor.OverrideReason.StartsWith(
                            "hunt-recovery:", System.StringComparison.Ordinal))
                    {
                        var rescueError = (
                            Mathf.Abs(actionExecutor.RawForward - actionExecutor.AppliedForward)
                            + Mathf.Abs(actionExecutor.RawTurn - actionExecutor.AppliedTurn)
                            + Mathf.Abs(actionExecutor.RawSprintOrEffort - actionExecutor.AppliedSprintOrEffort)) / 3f;
                        reward -= rescueError * rewardSettings.HuntRecoveryReliancePenalty;
                    }
                }
            }
            if (currentIntent == Common.AnimalIntentKind.Rest)
            {
                var rawMagnitude = Mathf.Abs(actionBuffer[CreatureActionSchema.IndexForward])
                    + Mathf.Abs(actionBuffer[CreatureActionSchema.IndexTurn])
                    + Mathf.Abs(actionBuffer[CreatureActionSchema.IndexSprintOrEffort]);
                reward -= rawMagnitude * rewardSettings.SleepRawActionPenaltyScale;
            }
            if (currentIntent != Common.AnimalIntentKind.Flee && postFleeRecoverySeconds <= 0f)
                escapeCompletionRewarded = false;
            previousIntent = currentIntent;
            return reward;
        }
    }
}

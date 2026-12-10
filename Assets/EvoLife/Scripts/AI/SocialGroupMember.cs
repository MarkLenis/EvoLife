using System.Collections.Generic;
using UnityEngine;
using EvoLife.Common;
using EvoLife.Creatures;

namespace EvoLife.AI
{
    /// <summary>
    /// Lightweight persistent herd/pack membership. Founders join nearby same-role groups;
    /// offspring inherit the nearest local group. Aggregates are local and deterministic.
    /// </summary>
    public sealed class SocialGroupMember : MonoBehaviour, ISocialGroupView
    {
        static readonly List<SocialGroupMember> Active = new List<SocialGroupMember>(128);
        static readonly SocialGroupMember[] CandidateBuffer = new SocialGroupMember[12];
        static readonly float[] CandidateDistances = new float[12];
        static readonly CreatureSpatialIndex SpatialIndex = new CreatureSpatialIndex(8f);
        static readonly SpatialCreature[] SpatialBuffer = new SpatialCreature[160];
        static readonly Dictionary<int, PackHuntTargetLease> PackHuntTargets =
            new Dictionary<int, PackHuntTargetLease>();
        static readonly Dictionary<int, GroupAggregate> GroupAggregates = new Dictionary<int, GroupAggregate>();
        static float lastSpatialRebuild = float.MinValue;
        static float lastGroupAggregateRebuild = float.MinValue;
        static int nextGroupId = 1;
        static int nextMemberKey = 1;

        [SerializeField] int groupId;
        [SerializeField] int formationIndex = -1;
        [SerializeField] float neighborRadius = 18f;
        [SerializeField, Min(0.5f)] float preferredSpacing = 2.4f;
        [SerializeField] CreatureIdentity identity;
        int memberKey;

        public int GroupId => groupId;
        public bool IsGroupLeader { get; private set; }
        public int GroupMemberCount { get; private set; } = 1;
        public int NearbyMemberCount { get; private set; }
        public Vector3 GroupCenter { get; private set; }
        public Vector3 GroupHeading { get; private set; }
        public Vector3 LeaderPosition { get; private set; }
        public int FormationIndex => Mathf.Max(0, formationIndex);
        public Vector3 NearestMemberDirection { get; private set; }
        public float NearestMemberDistance { get; private set; } = float.MaxValue;
        public Vector3 SeparationDirection { get; private set; }
        public float SeparationStrength { get; private set; }
        public float PreferredSpacing => preferredSpacing;

        void Awake()
        {
            if (identity == null) identity = GetComponent<CreatureIdentity>();
            memberKey = nextMemberKey++;
        }

        void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
            SpatialIndex.Register(transform, identity);
            RebuildSpatialIndex(true);
            AssignGroup();
            RebuildGroupAggregates(true);
            Refresh();
        }

        void OnDisable()
        {
            SpatialIndex.Unregister(transform);
            Active.Remove(this);
        }

        void FixedUpdate()
        {
            RebuildSpatialIndex(false);
            RebuildGroupAggregates(false);
            Refresh();
        }

        static void RebuildSpatialIndex(bool force)
        {
            if (!force && Mathf.Approximately(lastSpatialRebuild, Time.fixedTime)) return;
            SpatialIndex.Rebuild();
            lastSpatialRebuild = Time.fixedTime;
        }

        static void RebuildGroupAggregates(bool force)
        {
            if (!force && Mathf.Approximately(lastGroupAggregateRebuild, Time.fixedTime)) return;
            GroupAggregates.Clear();
            for (var i = 0; i < Active.Count; i++)
            {
                var member = Active[i];
                if (member == null || !member.gameObject.activeInHierarchy || member.groupId <= 0) continue;
                GroupAggregates.TryGetValue(member.groupId, out var aggregate);
                aggregate.CenterSum += member.transform.position;
                aggregate.HeadingSum += member.transform.forward;
                aggregate.Count++;
                var stableId = StableId(member);
                if (aggregate.Leader == null || stableId < aggregate.LeaderId)
                {
                    aggregate.Leader = member;
                    aggregate.LeaderId = stableId;
                }
                GroupAggregates[member.groupId] = aggregate;
            }
            lastGroupAggregateRebuild = Time.fixedTime;
        }

        static int QueryNearby(
            Vector3 position,
            float radius,
            CreatureRole? role = null,
            Transform exclude = null)
        {
            RebuildSpatialIndex(false);
            return SpatialIndex.Query(position, radius, SpatialBuffer, role, exclude);
        }

        void AssignGroup()
        {
            if (groupId > 0)
            {
                if (formationIndex < 0) formationIndex = AllocateFormationIndex();
                return;
            }
            var bestDistance = 12f * 12f;
            SocialGroupMember best = null;
            for (var i = 0; i < Active.Count; i++)
            {
                var other = Active[i];
                if (other == null || other == this || other.groupId <= 0 || !SameRole(other)) continue;
                var d = (other.transform.position - transform.position).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = other; }
            }

            groupId = best != null ? best.groupId : nextGroupId++;
            if (formationIndex < 0) formationIndex = AllocateFormationIndex();
        }

        int AllocateFormationIndex()
        {
            var slot = 0;
            while (slot < 256)
            {
                var occupied = false;
                for (var i = 0; i < Active.Count; i++)
                {
                    var member = Active[i];
                    if (member != null && member != this && member.groupId == groupId && member.formationIndex == slot)
                    {
                        occupied = true;
                        break;
                    }
                }
                if (!occupied) return slot;
                slot++;
            }
            return Mathf.Abs(memberKey) % 256;
        }

        void Refresh()
        {
            var center = Vector3.zero;
            var heading = Vector3.zero;
            var count = 0;
            var leaderId = int.MaxValue;
            SocialGroupMember leader = null;
            var ownId = StableId(this);
            var separation = Vector3.zero;
            var closestDistance = float.MaxValue;
            var closestDirection = Vector3.zero;
            var radiusSq = neighborRadius * neighborRadius;
            var queryCount = QueryNearby(transform.position, neighborRadius);
            for (var i = 0; i < queryCount; i++)
            {
                var member = SpatialBuffer[i].Transform != null
                    ? SpatialBuffer[i].Transform.GetComponent<SocialGroupMember>()
                    : null;
                if (member == null || member.groupId != groupId || !SameRole(member)) continue;
                var delta = member.transform.position - transform.position;
                delta.y = 0f;
                if (delta.sqrMagnitude > radiusSq) continue;
                center += member.transform.position;
                heading += member.transform.forward;
                count++;
                var id = StableId(member);
                if (id < leaderId) { leaderId = id; leader = member; }
            }

            // Separation is species-local rather than group-local. Independent herds can
            // share a meadow, but they must never collapse into the same physical point.
            for (var i = 0; i < queryCount; i++)
            {
                var member = SpatialBuffer[i].Transform != null
                    ? SpatialBuffer[i].Transform.GetComponent<SocialGroupMember>()
                    : null;
                if (member == null || member == this || !SameRole(member)) continue;
                var delta = member.transform.position - transform.position;
                delta.y = 0f;
                var distance = delta.magnitude;
                if (distance > neighborRadius) continue;
                var id = StableId(member);
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestDirection = distance > 0.001f ? delta / distance : DeterministicDirection(ownId, id);
                }
                if (distance < preferredSpacing)
                {
                    var away = distance > 0.001f ? -delta / distance : -DeterministicDirection(ownId, id);
                    separation += away * (1f - distance / preferredSpacing);
                }
            }

            NearbyMemberCount = Mathf.Max(0, count - 1);
            if (GroupAggregates.TryGetValue(groupId, out var aggregate) && aggregate.Count > 0)
            {
                GroupMemberCount = aggregate.Count;
                GroupCenter = aggregate.CenterSum / aggregate.Count;
                GroupHeading = aggregate.HeadingSum.sqrMagnitude > 0.001f
                    ? aggregate.HeadingSum.normalized : transform.forward;
                IsGroupLeader = aggregate.Leader == this;
                LeaderPosition = aggregate.Leader != null ? aggregate.Leader.transform.position : transform.position;
            }
            else
            {
                GroupMemberCount = Mathf.Max(1, count);
                GroupCenter = count > 0 ? center / count : transform.position;
                GroupHeading = heading.sqrMagnitude > 0.001f ? heading.normalized : transform.forward;
                IsGroupLeader = ownId == leaderId;
                LeaderPosition = leader != null ? leader.transform.position : transform.position;
            }
            NearestMemberDistance = closestDistance;
            NearestMemberDirection = closestDirection;
            // A symmetric crowd can make the summed vector cancel. The nearest-neighbour
            // fallback guarantees an escape direction even in a perfectly packed ring.
            SeparationDirection = separation.sqrMagnitude > 0.0001f
                ? (separation.normalized - closestDirection * 0.65f).normalized
                : closestDistance < preferredSpacing ? -closestDirection : Vector3.zero;
            SeparationStrength = closestDistance < preferredSpacing
                ? Mathf.Clamp01(1f - closestDistance / preferredSpacing)
                : 0f;
        }

        public Vector3 FormationTarget(Vector3 anchor, Vector3 heading, float spacingMultiplier = 1f)
        {
            var planarHeading = heading; planarHeading.y = 0f;
            if (planarHeading.sqrMagnitude < 0.001f) planarHeading = GroupHeading;
            if (planarHeading.sqrMagnitude < 0.001f) planarHeading = Vector3.forward;
            var rotation = Quaternion.LookRotation(planarHeading.normalized, Vector3.up);
            return anchor + rotation * FormationOffsetForIndex(FormationIndex, preferredSpacing * Mathf.Max(0.5f, spacingMultiplier));
        }

        public static Vector3 FormationOffsetForIndex(int index, float spacing)
        {
            if (index <= 0) return Vector3.zero;
            var follower = index - 1;
            var ring = 1;
            var ringStart = 0;
            while (follower >= ringStart + ring * 6)
            {
                ringStart += ring * 6;
                ring++;
            }
            var count = ring * 6;
            var slot = follower - ringStart;
            var angle = slot / (float)count * Mathf.PI * 2f + (ring % 2 == 0 ? Mathf.PI / count : 0f);
            var radius = ring * Mathf.Max(0.5f, spacing);
            return new Vector3(Mathf.Sin(angle) * radius, 0f, -Mathf.Cos(angle) * radius);
        }

        bool SameRole(SocialGroupMember other) => identity != null && other.identity != null && identity.Role == other.identity.Role;

        static int StableId(SocialGroupMember member) => member.identity != null && member.identity.Id.Value != 0
            ? member.identity.Id.Value
            : member.memberKey;

        static Vector3 DeterministicDirection(int first, int second)
        {
            var hash = unchecked(first * 73856093 ^ second * 19349663);
            var angle = (hash & 1023) / 1024f * Mathf.PI * 2f;
            return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        }

        public static bool TryFindNearestRole(
            Transform observer,
            CreatureIdentity observerIdentity,
            CreatureRole role,
            out Transform nearest,
            out float distance)
        {
            nearest = null;
            distance = float.MaxValue;
            if (observer == null) return false;
            var queryCount = QueryNearby(observer.position, 180f, role, observer);
            for (var i = 0; i < queryCount; i++)
            {
                var member = SpatialBuffer[i].Transform != null
                    ? SpatialBuffer[i].Transform.GetComponent<SocialGroupMember>()
                    : null;
                if (member == null || member.identity == null || member.identity == observerIdentity
                    || member.identity.Role != role || !member.gameObject.activeInHierarchy) continue;
                var delta = member.transform.position - observer.position;
                delta.y = 0f;
                var d = delta.magnitude;
                if (d < distance) { distance = d; nearest = member.transform; }
            }
            return nearest != null;
        }

        /// <summary>
        /// Writes the nearest live opposite-role kinematics in distance order. The
        /// caller owns the result buffer; this method performs no managed allocation.
        /// </summary>
        public static int FindNearestRoleSamples(
            Transform observer,
            CreatureIdentity observerIdentity,
            CreatureRole role,
            float radius,
            TacticalNeighborSample[] results)
        {
            if (results == null || results.Length == 0 || observer == null) return 0;
            var count = 0;
            var observerMotor = observer.GetComponent<PlanarMoveActionExecutor>();
            var observerVelocity = observer.forward * (observerMotor != null ? observerMotor.ActualSpeed : 0f);
            var queryCount = QueryNearby(observer.position, Mathf.Max(0.1f, radius), role, observer);
            for (var i = 0; i < queryCount; i++)
            {
                var target = SpatialBuffer[i].Transform;
                if (target == null) continue;
                var member = target.GetComponent<SocialGroupMember>();
                if (member == null || member.identity == null || member.identity == observerIdentity
                    || member.identity.Role != role || !member.gameObject.activeInHierarchy) continue;
                var vitals = member.GetComponent<CreatureVitals>();
                if (vitals != null && !vitals.IsAlive) continue;
                var delta = target.position - observer.position;
                delta.y = 0f;
                var distance = delta.magnitude;
                if (distance > radius) continue;
                var targetMotor = target.GetComponent<PlanarMoveActionExecutor>();
                var targetVelocity = target.forward * (targetMotor != null ? targetMotor.ActualSpeed : 0f);
                var sample = new TacticalNeighborSample
                {
                    Direction = distance > 0.001f ? delta / distance : observer.forward,
                    RelativeVelocity = targetVelocity - observerVelocity,
                    Distance = distance,
                    ActivelyHunting = target.GetComponent<EcologicalIntentController>()?.IsActivelyHunting == true,
                };

                var insert = Mathf.Min(count, results.Length - 1);
                if (count >= results.Length && distance >= results[results.Length - 1].Distance) continue;
                while (insert > 0 && results[insert - 1].Distance > distance)
                {
                    results[insert] = results[insert - 1];
                    insert--;
                }
                results[insert] = sample;
                count = Mathf.Min(results.Length, count + 1);
            }
            return count;
        }

        public static float DistanceToNearestRole(Vector3 position, CreatureRole role)
        {
            var distance = float.MaxValue;
            var queryCount = QueryNearby(position, 180f, role);
            for (var i = 0; i < queryCount; i++)
            {
                var member = SpatialBuffer[i].Transform != null
                    ? SpatialBuffer[i].Transform.GetComponent<SocialGroupMember>()
                    : null;
                if (member == null || member.identity == null || member.identity.Role != role
                    || !member.gameObject.activeInHierarchy) continue;
                var vitals = member.GetComponent<CreatureVitals>();
                if (vitals != null && !vitals.IsAlive) continue;
                var delta = member.transform.position - position;
                delta.y = 0f;
                distance = Mathf.Min(distance, delta.magnitude);
            }
            return distance;
        }

        /// <summary>Selects imminent danger, not simply the nearest predator.</summary>
        public static bool TryFindHighestRiskPredator(
            Transform observer,
            CreatureIdentity observerIdentity,
            out Transform selected,
            out float distance,
            out bool activelyHunting,
            out bool approaching)
        {
            selected = null;
            distance = float.MaxValue;
            activelyHunting = false;
            approaching = false;
            if (observer == null) return false;
            var bestScore = float.MinValue;
            var queryCount = QueryNearby(observer.position, 40f, CreatureRole.Predator, observer);
            for (var i = 0; i < queryCount; i++)
            {
                var member = SpatialBuffer[i].Transform != null
                    ? SpatialBuffer[i].Transform.GetComponent<SocialGroupMember>()
                    : null;
                if (member == null || member.identity == null || member.identity == observerIdentity
                    || member.identity.Role != CreatureRole.Predator || !member.gameObject.activeInHierarchy)
                    continue;
                var vitals = member.GetComponent<CreatureVitals>();
                if (vitals != null && !vitals.IsAlive) continue;
                var toObserver = observer.position - member.transform.position;
                toObserver.y = 0f;
                var candidateDistance = toObserver.magnitude;
                if (candidateDistance > 40f) continue;
                var ecology = member.GetComponent<EcologicalIntentController>();
                var active = ecology != null && ecology.IsActivelyHunting;
                var locomotion = member.GetComponent<ILocomotionTelemetry>();
                var isMoving = locomotion != null && locomotion.ActualSpeed > 0.45f;
                var closing = isMoving && candidateDistance > 0.001f
                    && Vector3.Dot(member.transform.forward, toObserver / candidateDistance) > 0.50f;
                var relevantDistance = active
                    ? PredationEcology.ActiveAlertDistance
                    : closing ? PredationEcology.ApproachingAlertDistance : PredationEcology.PassiveAlertDistance;
                if (candidateDistance > relevantDistance) continue;
                var score = PredationEcology.ThreatScore(candidateDistance, active, closing);
                if (score <= bestScore) continue;
                bestScore = score;
                selected = member.transform;
                distance = candidateDistance;
                activelyHunting = active;
                approaching = closing;
            }
            return selected != null;
        }

        public static bool TryFindDistributedRole(
            Transform observer,
            CreatureIdentity observerIdentity,
            CreatureRole role,
            int selector,
            int candidateCount,
            out Transform selected,
            out float distance)
        {
            selected = null;
            distance = float.MaxValue;
            if (observer == null) return false;
            var capacity = Mathf.Min(CandidateBuffer.Length, Mathf.Max(1, candidateCount));
            for (var i = 0; i < capacity; i++)
            {
                CandidateBuffer[i] = null;
                CandidateDistances[i] = float.MaxValue;
            }
            var count = 0;
            var queryCount = QueryNearby(observer.position, 180f, role, observer);
            for (var i = 0; i < queryCount; i++)
            {
                var member = SpatialBuffer[i].Transform != null
                    ? SpatialBuffer[i].Transform.GetComponent<SocialGroupMember>()
                    : null;
                if (member == null || member.identity == null || member.identity == observerIdentity
                    || member.identity.Role != role || !member.gameObject.activeInHierarchy) continue;
                var candidateDistance = (member.transform.position - observer.position).sqrMagnitude;
                var insert = Mathf.Min(count, capacity - 1);
                if (count >= capacity && candidateDistance >= CandidateDistances[capacity - 1]) continue;
                while (insert > 0 && CandidateDistances[insert - 1] > candidateDistance)
                {
                    CandidateBuffer[insert] = CandidateBuffer[insert - 1];
                    CandidateDistances[insert] = CandidateDistances[insert - 1];
                    insert--;
                }
                CandidateBuffer[insert] = member;
                CandidateDistances[insert] = candidateDistance;
                count = Mathf.Min(capacity, count + 1);
            }
            if (count == 0) return false;
            var choice = Mathf.Abs(selector) % count;
            selected = CandidateBuffer[choice].transform;
            distance = Vector3.Distance(observer.position, selected.position);
            return true;
        }

        /// <summary>
        /// Chooses prey by encounter distance and biological vulnerability instead of
        /// selecting an arbitrary member of the nearest herd. This models the testing
        /// phase of a hunt while remaining deterministic for a frozen evaluation seed.
        /// </summary>
        public static bool TryFindVulnerableHerbivore(
            Transform observer,
            CreatureIdentity observerIdentity,
            float maxDistance,
            int selector,
            out Transform selected,
            out float distance)
        {
            selected = null;
            distance = float.MaxValue;
            if (observer == null || maxDistance <= 0f) return false;

            var bestScore = float.MinValue;
            var bestTie = int.MaxValue;
            var queryCount = QueryNearby(observer.position, maxDistance, CreatureRole.Herbivore, observer);
            for (var i = 0; i < queryCount; i++)
            {
                var member = SpatialBuffer[i].Transform != null
                    ? SpatialBuffer[i].Transform.GetComponent<SocialGroupMember>()
                    : null;
                if (member == null || member.identity == null || member.identity == observerIdentity
                    || member.identity.Role != CreatureRole.Herbivore || !member.gameObject.activeInHierarchy)
                    continue;

                var planar = member.transform.position - observer.position;
                planar.y = 0f;
                var candidateDistance = planar.magnitude;
                if (candidateDistance > maxDistance) continue;

                var vitals = member.GetComponent<CreatureVitals>();
                if (vitals == null || !vitals.IsAlive) continue;
                var isolation = member.NearbyMemberCount <= 0
                    ? 1f
                    : Mathf.Clamp01(Vector3.Distance(member.transform.position, member.GroupCenter) / 10f);
                var vulnerability = PredationEcology.Vulnerability(
                    Ratio(vitals.Health, vitals.MaxHealth),
                    Ratio(vitals.Energy, vitals.MaxEnergy),
                    Ratio(vitals.Hunger, vitals.MaxHunger),
                    Ratio(vitals.Thirst, vitals.MaxThirst),
                    Ratio(vitals.Age, vitals.MaxAge),
                    isolation);
                var encounter = 1f - Mathf.Clamp01(candidateDistance / maxDistance);
                var score = vulnerability * 0.72f + encounter * 0.28f;
                var tie = unchecked(StableId(member) ^ selector * 486187739);
                if (score > bestScore + 0.0001f || (Mathf.Abs(score - bestScore) <= 0.0001f && tie < bestTie))
                {
                    bestScore = score;
                    bestTie = tie;
                    selected = member.transform;
                    distance = candidateDistance;
                }
            }
            return selected != null;
        }

        public static bool TryGetPackHuntTarget(int packId, out Transform target)
        {
            if (packId > 0 && PackHuntTargets.TryGetValue(packId, out var lease)
                && Time.time <= lease.ExpiresAt
                && lease.Target != null && lease.Target.gameObject.activeInHierarchy)
            {
                target = lease.Target;
                var identity = target.GetComponent<CreatureIdentity>();
                var vitals = target.GetComponent<CreatureVitals>();
                if (identity != null && identity.Role == CreatureRole.Herbivore
                    && vitals != null && vitals.IsAlive)
                    return true;
            }

            if (packId > 0) PackHuntTargets.Remove(packId);
            target = null;
            return false;
        }

        public static void SetPackHuntTarget(int packId, Transform target)
        {
            if (packId > 0 && target != null)
            {
                PackHuntTargets[packId] = new PackHuntTargetLease
                {
                    Target = target,
                    ExpiresAt = Time.time + PredationEcology.MaximumHuntBoutSeconds + 0.5f,
                };
            }
        }

        public static void ClearPackHuntTarget(int packId)
        {
            if (packId > 0) PackHuntTargets.Remove(packId);
        }

        static float Ratio(float value, float maximum) =>
            maximum > 0f ? Mathf.Clamp01(value / maximum) : 0f;

        struct GroupAggregate
        {
            public Vector3 CenterSum;
            public Vector3 HeadingSum;
            public int Count;
            public int LeaderId;
            public SocialGroupMember Leader;
        }

        struct PackHuntTargetLease
        {
            public Transform Target;
            public float ExpiresAt;
        }
    }
}

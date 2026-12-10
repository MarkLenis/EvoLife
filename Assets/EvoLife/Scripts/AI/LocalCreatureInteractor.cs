using System;
using UnityEngine;
using EvoLife.Common;
using EvoLife.Creatures;
using EvoLife.Environment;

namespace EvoLife.AI
{
    /// <summary>
    /// Local eat / drink / attack / rest / reproduce-request using the same sense radius
    /// as PPO sensors. Shared by learned and scripted policies through the canonical
    /// action executor. Does not consult <c>PopulationTracker</c> or other global registries.
    /// </summary>
    public sealed class LocalCreatureInteractor : ICreatureInteractor, ICreatureInteractionOutcomeSource
    {
        const int ColliderBufferSize = 32;

        readonly CreatureVitals vitals;
        readonly Transform origin;
        readonly ResourceRegistry resources;
        readonly ICreatureIdentity self;
        readonly Func<float> senseRange;
        readonly ScriptedBaselineSettings settings;
        readonly IReproductionRequestHandler reproduction;
        readonly Collider[] colliderBuffer = new Collider[ColliderBufferSize];
        float nextPredatorFeedTime;
        float nextHerbivoreForageTime;
        float nextDrinkTime;
        float nextAttackTime;

        public CreatureInteractionOutcome LastOutcome { get; private set; }

        public LocalCreatureInteractor(
            CreatureVitals vitals,
            Transform origin,
            ResourceRegistry resources,
            ICreatureIdentity self,
            Func<float> senseRange,
            ScriptedBaselineSettings settings,
            IReproductionRequestHandler reproduction = null)
        {
            this.vitals = vitals;
            this.origin = origin;
            this.resources = resources;
            this.self = self;
            this.senseRange = senseRange;
            this.settings = settings ?? ScriptedBaselineSettings.HerbivoreDefaults();
            this.reproduction = reproduction;
        }

        public bool TryEat()
        {
            if (self != null && self.Role == CreatureRole.Predator)
            {
                if (Time.time < nextPredatorFeedTime)
                {
                    Fail(CreatureActionSchema.InteractionEat, InteractionFailureReason.Cooldown);
                    return false;
                }
                var range = ResolveRange() * Mathf.Clamp01(settings.InteractDistance);
                if (CarcassFood.TryFindNearest(origin.position, range, out var carcass, out _))
                {
                    // A pack now occupies and consumes a deer over an observable feeding
                    // period instead of deleting all nutrition in a few decision ticks.
                    var eaten = carcass.Consume(Mathf.Min(2.5f, settings.FoodConsumeRequest));
                    if (eaten > 0f) nextPredatorFeedTime = Time.time + 3f;
                    // Ninety carcass units now provide 360 hunger points: enough for
                    // roughly one four-wolf pack without making a kill an instant refill.
                    var nutrition = eaten * 4f;
                    vitals.ConsumeFood(nutrition, eaten * 1.5f);
                    origin.GetComponent<EcologicalIntentController>()
                        ?.NotifyCarcassNutritionConsumed(nutrition);
                    Resolve(CreatureActionSchema.InteractionEat, eaten > 0f, carcass.transform);
                    return eaten > 0f;
                }
                Fail(CreatureActionSchema.InteractionEat, InteractionFailureReason.NoTarget);
                return false;
            }

            if (Time.time < nextHerbivoreForageTime)
            {
                Fail(CreatureActionSchema.InteractionEat, InteractionFailureReason.Cooldown);
                return false;
            }
            var succeeded = ConsumeKind(ResourceKind.Plant, settings.FoodConsumeRequest, eaten =>
            {
                var energy = settings.FoodConsumeRequest > 0.0001f
                    ? settings.FoodEnergyGain * (eaten / settings.FoodConsumeRequest)
                    : 0f;
                vitals.ConsumeFood(eaten, energy);
            });
            if (succeeded) nextHerbivoreForageTime = Time.time + 0.75f;
            if (!succeeded && LastOutcome.Interaction != CreatureActionSchema.InteractionEat)
                Fail(CreatureActionSchema.InteractionEat, InteractionFailureReason.Unavailable);
            return succeeded;
        }

        public bool TryDrink()
        {
            if (Time.time < nextDrinkTime)
            {
                Fail(CreatureActionSchema.InteractionDrink, InteractionFailureReason.Cooldown);
                return false;
            }
            var succeeded = ConsumeKind(ResourceKind.Water, settings.DrinkRequest, taken =>
            {
                vitals.Drink(taken);
            });
            if (succeeded) nextDrinkTime = Time.time + 0.75f;
            if (!succeeded && LastOutcome.Interaction != CreatureActionSchema.InteractionDrink)
                Fail(CreatureActionSchema.InteractionDrink, InteractionFailureReason.Unavailable);
            return succeeded;
        }

        public bool TryAttack()
        {
            if (vitals == null || origin == null || !vitals.IsAlive)
            {
                Fail(CreatureActionSchema.InteractionAttack, InteractionFailureReason.InvalidActor);
                return false;
            }

            if (Time.time < nextAttackTime)
            {
                Fail(CreatureActionSchema.InteractionAttack, InteractionFailureReason.Cooldown);
                return false;
            }

            if (self != null && self.Role != CreatureRole.Predator)
            {
                Fail(CreatureActionSchema.InteractionAttack, InteractionFailureReason.WrongRole);
                return false;
            }

            var range = ResolveRange();
            var attackRange = Mathf.Max(2.8f, range * Mathf.Clamp01(settings.AttackDistance));
            if (attackRange <= 0f)
            {
                Fail(CreatureActionSchema.InteractionAttack, InteractionFailureReason.OutOfRange);
                return false;
            }

            var count = Physics.OverlapSphereNonAlloc(
                origin.position,
                attackRange,
                colliderBuffer,
                SimulationLayers.CreatureMask,
                QueryTriggerInteraction.Ignore);
            CreatureVitals best = null;
            var bestSqr = attackRange * attackRange;

            for (var i = 0; i < count; i++)
            {
                var col = colliderBuffer[i];
                if (col == null)
                {
                    continue;
                }

                var identity = col.GetComponentInParent<CreatureIdentity>();
                if (identity == null || ReferenceEquals(identity, self))
                {
                    continue;
                }

                if (identity.Role != CreatureRole.Herbivore)
                {
                    continue;
                }

                var targetVitals = col.GetComponentInParent<CreatureVitals>();
                if (targetVitals == null || !targetVitals.IsAlive || ReferenceEquals(targetVitals, vitals))
                {
                    continue;
                }

                var sqr = (col.transform.position - origin.position).sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    best = targetVitals;
                }
            }

            if (best == null)
            {
                Fail(CreatureActionSchema.InteractionAttack, InteractionFailureReason.NoTarget);
                return false;
            }

            var targetGroup = best.GetComponent<SocialGroupMember>();
            var isolation = targetGroup == null || targetGroup.NearbyMemberCount <= 0
                ? 1f
                : Mathf.Clamp01(Vector3.Distance(best.transform.position, targetGroup.GroupCenter) / 10f);
            var vulnerability = PredationEcology.Vulnerability(
                Ratio(best.Health, best.MaxHealth),
                Ratio(best.Energy, best.MaxEnergy),
                Ratio(best.Hunger, best.MaxHunger),
                Ratio(best.Thirst, best.MaxThirst),
                Ratio(best.Age, best.MaxAge),
                isolation);
            var ownGroup = origin.GetComponent<SocialGroupMember>();
            var packSupport = ownGroup != null ? ownGroup.NearbyMemberCount : 0;
            best.ApplyDamage(
                PredationEcology.AttackDamage(settings.AttackDamage, vulnerability, packSupport),
                DeathCause.Predation);
            nextAttackTime = Time.time + 0.40f;
            vitals.CurrentActivity = ActivityLevel.Attacking;
            var killed = !best.IsAlive;
            if (killed)
            {
                // Nutrition is provided by the timed carcass feeding phase.
            }

            Resolve(CreatureActionSchema.InteractionAttack, true, best.transform, killed);
            return true;
        }

        public void SetResting()
        {
            if (vitals != null)
            {
                vitals.CurrentActivity = ActivityLevel.Resting;
            }

            if (vitals != null) Resolve(CreatureActionSchema.InteractionRest, true, origin);
            else Fail(CreatureActionSchema.InteractionRest, InteractionFailureReason.InvalidActor);
        }

        public void RequestReproduce()
        {
            reproduction?.HandleReproduceRequest();
            if (reproduction != null) Resolve(CreatureActionSchema.InteractionReproduceRequest, true, origin);
            else Fail(CreatureActionSchema.InteractionReproduceRequest, InteractionFailureReason.Unavailable);
        }

        bool ConsumeKind(ResourceKind kind, float requested, Action<float> applyTaken)
        {
            if (vitals == null || origin == null || resources == null || applyTaken == null || !vitals.IsAlive)
            {
                Fail(kind == ResourceKind.Plant ? CreatureActionSchema.InteractionEat : CreatureActionSchema.InteractionDrink,
                    InteractionFailureReason.InvalidActor);
                return false;
            }

            var range = ResolveRange();
            var interactRange = Mathf.Max(2.2f, range * Mathf.Clamp01(settings.InteractDistance));
            if (interactRange <= 0f)
            {
                Fail(kind == ResourceKind.Plant ? CreatureActionSchema.InteractionEat : CreatureActionSchema.InteractionDrink,
                    InteractionFailureReason.OutOfRange);
                return false;
            }

            IResourceNode node = null;
            var ecologicalIntent = origin.GetComponent<EcologicalIntentController>();
            if (ecologicalIntent != null)
                ecologicalIntent.TryGetAssignedResource(kind, out node);
            if (node == null)
                node = resources.FindNearest(origin.position, kind, range);
            if (node == null || node.IsDepleted)
            {
                Fail(kind == ResourceKind.Plant ? CreatureActionSchema.InteractionEat : CreatureActionSchema.InteractionDrink,
                    node == null ? InteractionFailureReason.NoTarget : InteractionFailureReason.Depleted);
                return false;
            }

            var interactionPosition = node.Position;
            if (node is IWaterAccessProvider water
                && water.TryGetNearestAccessPoint(origin.position, out var accessPoint))
            {
                interactionPosition = accessPoint;
            }

            var offset = interactionPosition - origin.position;
            offset.y = 0f;
            if (offset.sqrMagnitude > interactRange * interactRange)
            {
                Fail(kind == ResourceKind.Plant ? CreatureActionSchema.InteractionEat : CreatureActionSchema.InteractionDrink,
                    InteractionFailureReason.OutOfRange, node as Component);
                return false;
            }

            var taken = node.TryConsume(Mathf.Max(0f, requested));
            if (taken <= 0f)
            {
                Fail(kind == ResourceKind.Plant ? CreatureActionSchema.InteractionEat : CreatureActionSchema.InteractionDrink,
                    InteractionFailureReason.Depleted, node as Component);
                return false;
            }

            applyTaken(taken);
            Resolve(kind == ResourceKind.Plant ? CreatureActionSchema.InteractionEat : CreatureActionSchema.InteractionDrink,
                true, node as Component, false, interactionPosition);
            return true;
        }

        void Fail(int interaction, InteractionFailureReason reason, Component target = null) =>
            LastOutcome = new CreatureInteractionOutcome(interaction, false, false, reason,
                target != null ? target.transform : null,
                target != null ? target.transform.position : origin != null ? origin.position : Vector3.zero);

        void Resolve(int interaction, bool succeeded, Transform target, bool killed = false) =>
            Resolve(interaction, succeeded, target, killed,
                target != null ? target.position : origin != null ? origin.position : Vector3.zero);

        void Resolve(int interaction, bool succeeded, Component target, bool killed, Vector3 contactPoint) =>
            Resolve(interaction, succeeded, target != null ? target.transform : null, killed, contactPoint);

        void Resolve(int interaction, bool succeeded, Transform target, bool killed, Vector3 contactPoint) =>
            LastOutcome = new CreatureInteractionOutcome(interaction, succeeded, killed,
                succeeded ? InteractionFailureReason.None : InteractionFailureReason.Unavailable,
                target, contactPoint);

        float ResolveRange()
        {
            var range = senseRange != null ? senseRange() : 0f;
            return range > 0f ? range : 0f;
        }

        static float Ratio(float value, float maximum) =>
            maximum > 0f ? Mathf.Clamp01(value / maximum) : 0f;
    }
}

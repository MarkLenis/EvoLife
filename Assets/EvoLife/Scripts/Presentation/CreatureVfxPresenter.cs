using UnityEngine;
using EvoLife.AI;
using EvoLife.Common;
using EvoLife.Creatures;
using EvoLife.Environment;

namespace EvoLife.Presentation
{
    /// <summary>Converts resolved creature events into effects from the shared bounded pool.</summary>
    public sealed class CreatureVfxPresenter : MonoBehaviour, ICreatureRetirementCue, IDemoNavigationCue
    {
        CreatureVitals vitals;
        ILocomotionTelemetry locomotion;
        PlanarMoveActionExecutor executor;
        EnvironmentalEventManager events;
        Transform muzzle;
        Transform feet;
        Transform impact;
        float nextDustAt;
        float nextHitAt;
        float nextNavigationCueAt;
        float nextSickAt;

        void Awake()
        {
            if (Application.isBatchMode) { enabled = false; return; }
            vitals = GetComponent<CreatureVitals>();
            locomotion = GetComponent<ILocomotionTelemetry>();
            executor = GetComponent<PlanarMoveActionExecutor>();
            EnsureAnchors();
            if (vitals != null)
            {
                vitals.HealthChanged += OnHealthChanged;
                vitals.Died += OnDied;
            }
            if (executor != null) executor.InteractionResolved += OnInteractionResolved;
        }

        void Start()
        {
            events = FindObjectOfType<EnvironmentalEventManager>();
            CreatureVfxPool.Instance.Play(
                Time.timeSinceLevelLoad < 2f ? CreatureVfxKind.Spawn : CreatureVfxKind.Birth,
                impact.position);
        }

        void OnDestroy()
        {
            if (vitals != null)
            {
                vitals.HealthChanged -= OnHealthChanged;
                vitals.Died -= OnDied;
            }
            if (executor != null) executor.InteractionResolved -= OnInteractionResolved;
        }

        void Update()
        {
            if (locomotion != null && locomotion.ActualSpeed > 2.5f && Time.unscaledTime >= nextDustAt)
            {
                nextDustAt = Time.unscaledTime + 0.18f;
                CreatureVfxPool.Instance.Play(CreatureVfxKind.Dust, feet.position);
            }

            if (vitals != null && vitals.IsAlive && events != null
                && events.HasActiveEvent(EnvironmentalEventKind.DiseasePressure)
                && vitals.MaxHealth > 0f
                && vitals.Health < vitals.MaxHealth * 0.88f
                && Time.unscaledTime >= nextSickAt)
            {
                nextSickAt = Time.unscaledTime + 1.35f;
                CreatureVfxPool.Instance.Play(CreatureVfxKind.Sick, muzzle.position, 4);
            }
        }

        void OnInteractionResolved(CreatureInteractionOutcome outcome)
        {
            if (outcome.FailureReason == InteractionFailureReason.Cooldown) return;
            switch (outcome.Interaction)
            {
                case CreatureActionSchema.InteractionEat:
                    if (outcome.Succeeded)
                        CreatureVfxPool.Instance.Play(CreatureVfxKind.Eat, Contact(outcome, muzzle.position));
                    break;
                case CreatureActionSchema.InteractionDrink:
                    if (outcome.Succeeded)
                        CreatureVfxPool.Instance.Play(CreatureVfxKind.Drink, Contact(outcome, muzzle.position));
                    break;
                case CreatureActionSchema.InteractionAttack:
                    CreatureVfxPool.Instance.Play(CreatureVfxKind.Attack, muzzle.position);
                    break;
            }
        }

        void OnHealthChanged(HealthChangedEventArgs args)
        {
            if (args.Delta >= -0.01f || Time.unscaledTime < nextHitAt) return;
            nextHitAt = Time.unscaledTime + 0.22f;
            CreatureVfxPool.Instance.Play(CreatureVfxKind.Hit, impact.position);
        }

        void OnDied(CreatureDiedEventArgs _) =>
            CreatureVfxPool.Instance.Play(CreatureVfxKind.Death, impact.position);

        public void PlayRetirementCue()
        {
            if (!Application.isBatchMode)
                CreatureVfxPool.Instance.Play(CreatureVfxKind.Departure, impact.position);
        }

        public void PlayObstacleAvoidanceCue(bool sharpTurn)
        {
            if (Application.isBatchMode || Time.unscaledTime < nextNavigationCueAt) return;
            nextNavigationCueAt = Time.unscaledTime + 0.5f;
            CreatureVfxPool.Instance.Play(CreatureVfxKind.Avoidance, feet.position, sharpTurn ? 4 : 2);
        }

        void EnsureAnchors()
        {
            var renderers = GetComponentsInChildren<Renderer>(true);
            var bounds = new Bounds(transform.position + Vector3.up * 0.5f, Vector3.one);
            if (renderers.Length > 0)
            {
                bounds = renderers[0].bounds;
                for (var i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            }
            feet = EnsureAnchor("VfxFeet", new Vector3(bounds.center.x, bounds.min.y + 0.05f, bounds.center.z));
            muzzle = EnsureAnchor("VfxMuzzle", bounds.center + transform.forward * bounds.extents.z * 0.9f);
            impact = EnsureAnchor("VfxImpact", bounds.center + Vector3.up * bounds.extents.y * 0.15f);
        }

        Transform EnsureAnchor(string anchorName, Vector3 worldPosition)
        {
            var found = transform.Find(anchorName);
            if (found != null) return found;
            var anchor = new GameObject(anchorName).transform;
            anchor.SetParent(transform, false);
            anchor.position = worldPosition;
            return anchor;
        }

        static Vector3 Contact(CreatureInteractionOutcome outcome, Vector3 fallback) =>
            outcome.ContactPoint.sqrMagnitude > 0.0001f ? outcome.ContactPoint : fallback;
    }
}

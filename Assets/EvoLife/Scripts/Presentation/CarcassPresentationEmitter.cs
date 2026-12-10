using UnityEngine;
using EvoLife.AI;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Converts a simulation carcass into the animal's real presentation model. This
    /// lives outside AI so headless simulation never depends on imported art assets.
    /// </summary>
    public sealed class CarcassPresentationEmitter : MonoBehaviour
    {
        static readonly int DeathState = Animator.StringToHash("Base Layer.Death");

        void OnEnable() => CarcassEmitter.CarcassCreated += OnCarcassCreated;
        void OnDisable() => CarcassEmitter.CarcassCreated -= OnCarcassCreated;

        void OnCarcassCreated(CarcassCreatedEvent created)
        {
            if (Application.isBatchMode || created.SourceCreature != transform || created.CarcassRoot == null)
                return;

            var sourceVisualRoot = transform.Find(PresentationPrimitives.VisualRootName);
            if (sourceVisualRoot != null)
            {
                var fade = sourceVisualRoot.GetComponent<DeathVisualFade>()
                    ?? sourceVisualRoot.gameObject.AddComponent<DeathVisualFade>();
                fade.Begin(0.32f);
            }

            var source = sourceVisualRoot;
            GameObject visual;
            Animator liveAnimator = null;
            if (source != null && source.childCount > 0)
            {
                visual = Instantiate(source.gameObject, created.CarcassRoot, false);
                visual.name = "Dead" + (created.Role == EvoLife.Common.CreatureRole.Predator ? "Wolf" : "Deer");
                ImportedVisualUtility.PrepareHierarchy(visual);
                liveAnimator = transform.GetComponentInChildren<Animator>(true);
            }
            else
            {
                visual = new GameObject(
                    "Dead" + (created.Role == EvoLife.Common.CreatureRole.Predator ? "Wolf" : "Deer"));
                visual.transform.SetParent(created.CarcassRoot, false);
                CreaturePresentation.BuildMeshes(visual.transform, created.Role);
            }

            visual.transform.localPosition = Vector3.zero;
            CreaturePresentation.EnsureContactShadow(created.CarcassRoot, created.Role, true);
            var animator = visual.GetComponentInChildren<Animator>(true);
            if (animator != null && animator.runtimeAnimatorController != null && animator.HasState(0, DeathState))
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.SetInteger("Activity", 4);
                var terminal = visual.GetComponent<TerminalDeathPose>()
                    ?? visual.AddComponent<TerminalDeathPose>();
                var startAt = 0f;
                if (liveAnimator != null && liveAnimator.HasState(0, DeathState))
                {
                    var liveState = liveAnimator.GetCurrentAnimatorStateInfo(0);
                    if (liveState.fullPathHash == DeathState)
                    {
                        startAt = Mathf.Clamp01(liveState.normalizedTime);
                    }
                }

                terminal.Play(animator, DeathState, startAt > 0.05f ? Mathf.Max(startAt, 0.82f) : 0.97f);
                if (startAt > 0.05f)
                {
                    animator.Play(DeathState, 0, startAt);
                }
            }
            else
            {
                // Retain the real skinned model and materials even if an asset pack lacks a death clip.
                var yaw = Mathf.Abs(created.CreatureId * 47) % 360;
                visual.transform.localRotation = Quaternion.Euler(0f, yaw, 82f) * visual.transform.localRotation;
                visual.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            }

            if (!Application.isBatchMode)
            {
                var deathBurst = PresentationParticleFactory.Create(
                    created.CarcassRoot, "DeathBurst", new Color(0.42f, 0.34f, 0.26f, 0.75f),
                    0f, 1.4f, 1.1f, 0.18f, 0.7f, 36, true);
                var emission = deathBurst.emission;
                emission.rateOverTime = 0f;
                PresentationParticleFactory.Burst(deathBurst, 18);
            }
        }
    }
}

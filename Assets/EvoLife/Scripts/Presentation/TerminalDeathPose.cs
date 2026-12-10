using UnityEngine;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Plays a terminal animation once and freezes its final authored pose. This is a
    /// runtime safeguard for imported clips, so a stale importer flag cannot make a
    /// carcass repeatedly stand up and fall over.
    /// </summary>
    public sealed class TerminalDeathPose : MonoBehaviour
    {
        Animator animator;
        int stateHash;
        float freezeNormalizedTime = 0.97f;

        public void Play(Animator target, int fullPathStateHash, float freezeAt = 0.97f)
        {
            animator = target;
            stateHash = fullPathStateHash;
            freezeNormalizedTime = Mathf.Clamp(freezeAt, 0.8f, 0.995f);
            if (animator == null) return;
            animator.speed = 1f;
            animator.Play(stateHash, 0, 0f);
            enabled = true;
        }

        void LateUpdate()
        {
            if (animator == null)
            {
                enabled = false;
                return;
            }

            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.fullPathHash != stateHash || state.normalizedTime < freezeNormalizedTime)
                return;

            animator.Play(stateHash, 0, freezeNormalizedTime);
            animator.Update(0f);
            animator.speed = 0f;
            enabled = false;
        }
    }
}

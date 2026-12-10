using UnityEngine;
using EvoLife.Creatures;
using EvoLife.Presentation;

namespace EvoLife.Presentation
{
    /// <summary>Presentation-only juvenile growth; physics and simulation scale stay authoritative.</summary>
    public sealed class JuvenileVisualGrowth : MonoBehaviour
    {
        [SerializeField, Range(0.3f, 1f)] float birthScale = 0.52f;
        [SerializeField, Min(1f)] float growthSeconds = 35f;
        CreatureIdentity identity;
        CreatureVitals vitals;
        Transform visual;
        Vector3 adultScale = Vector3.one;
        bool captured;

        void Update()
        {
            if (identity == null) identity = GetComponent<CreatureIdentity>();
            if (vitals == null) vitals = GetComponent<CreatureVitals>();
            if (visual == null)
            {
                visual = transform.Find(PresentationPrimitives.VisualRootName);
                if (visual != null && !captured) { adultScale = visual.localScale; captured = true; }
            }
            if (visual == null || identity == null || vitals == null || identity.Generation <= 0) return;
            var scale = Mathf.Lerp(birthScale, 1f, Mathf.SmoothStep(0f, 1f, vitals.Age / growthSeconds));
            visual.localScale = adultScale * scale;
        }
    }
}

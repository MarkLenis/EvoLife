using System.Collections.Generic;
using UnityEngine;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Stylized fire cluster: teardrop flame cards, radial ground bloom, billboarded smoke.
    /// </summary>
    public sealed class WildfireMeshBeacon : MonoBehaviour
    {
        readonly List<Transform> beds = new List<Transform>(16);
        readonly List<Vector3> bedBases = new List<Vector3>(16);
        readonly List<Transform> flames = new List<Transform>(24);
        readonly List<Vector3> flameBases = new List<Vector3>(24);
        readonly List<Transform> smokes = new List<Transform>(16);
        readonly List<Vector3> smokeBases = new List<Vector3>(16);
        readonly List<Transform> embers = new List<Transform>(16);
        readonly List<Vector3> emberBases = new List<Vector3>(16);
        Light fireLight;
        float phase;

        public void Configure(
            IList<Transform> groundBeds,
            IList<Transform> flameCards,
            IList<Transform> smokeCards,
            IList<Transform> emberCards,
            Light light)
        {
            beds.Clear();
            bedBases.Clear();
            flames.Clear();
            flameBases.Clear();
            smokes.Clear();
            smokeBases.Clear();
            embers.Clear();
            emberBases.Clear();
            CollectScales(groundBeds, beds, bedBases);
            CollectScales(flameCards, flames, flameBases);
            CollectPositions(smokeCards, smokes, smokeBases);
            CollectPositions(emberCards, embers, emberBases);
            fireLight = light;
            phase = (transform.position.x + transform.position.z) * 0.17f;
        }

        void LateUpdate()
        {
            if (!gameObject.activeInHierarchy)
            {
                return;
            }

            var time = Time.time;
            var camera = Camera.main;
            for (var i = 0; i < beds.Count; i++)
            {
                var bed = beds[i];
                if (bed == null)
                {
                    continue;
                }

                var pulse = 0.88f + 0.12f * Mathf.Sin(time * (7.5f + i * 0.41f) + phase);
                var basis = bedBases[i];
                bed.localScale = new Vector3(basis.x * pulse, basis.y * pulse, basis.z);
            }

            for (var i = 0; i < flames.Count; i++)
            {
                var flame = flames[i];
                if (flame == null)
                {
                    continue;
                }

                var wave = 0.84f + 0.16f * Mathf.Sin(time * (10.5f + i * 0.47f) + phase + i);
                var lean = Mathf.Sin(time * (3.6f + i * 0.23f) + phase) * 11f;
                var basis = flameBases[i];
                flame.localScale = new Vector3(basis.x * (0.92f + wave * 0.08f), basis.y * wave, basis.z);
                FaceCameraUpright(flame, camera, lean);
            }

            for (var i = 0; i < smokes.Count; i++)
            {
                var smoke = smokes[i];
                if (smoke == null)
                {
                    continue;
                }

                var lift = smokeBases[i];
                lift.y += 0.7f + 0.55f * Mathf.Sin(time * 0.55f + i + phase);
                lift.x += Mathf.Sin(time * 0.28f + i) * 0.55f;
                smoke.localPosition = lift;
                FaceCamera(smoke, camera);
            }

            for (var i = 0; i < embers.Count; i++)
            {
                var ember = embers[i];
                if (ember == null)
                {
                    continue;
                }

                var lift = emberBases[i];
                var cycle = Mathf.Repeat(time * (0.55f + (i % 3) * 0.12f) + i * 0.37f + phase, 1f);
                lift.y += cycle * 3.8f;
                lift.x += Mathf.Sin(time * 1.4f + i) * 0.45f;
                ember.localPosition = lift;
                ember.localScale = Vector3.one * (0.35f + (1f - cycle) * 0.55f);
                FaceCameraUpright(ember, camera, 0f);
            }

            if (fireLight != null)
            {
                fireLight.intensity = 6.2f + 2.8f * Mathf.Abs(Mathf.Sin(time * 8.8f + phase));
            }
        }

        static void CollectScales(IList<Transform> source, List<Transform> dest, List<Vector3> scales)
        {
            if (source == null)
            {
                return;
            }

            for (var i = 0; i < source.Count; i++)
            {
                if (source[i] == null)
                {
                    continue;
                }

                dest.Add(source[i]);
                scales.Add(source[i].localScale);
            }
        }

        static void CollectPositions(IList<Transform> source, List<Transform> dest, List<Vector3> positions)
        {
            if (source == null)
            {
                return;
            }

            for (var i = 0; i < source.Count; i++)
            {
                if (source[i] == null)
                {
                    continue;
                }

                dest.Add(source[i]);
                positions.Add(source[i].localPosition);
            }
        }

        static void FaceCameraUpright(Transform card, Camera camera, float lean)
        {
            if (card == null || camera == null)
            {
                return;
            }

            var planar = camera.transform.position - card.position;
            planar.y = 0f;
            if (planar.sqrMagnitude < 0.01f)
            {
                return;
            }

            card.rotation = Quaternion.LookRotation(planar.normalized, Vector3.up)
                * Quaternion.Euler(0f, 0f, lean);
        }

        static void FaceCamera(Transform card, Camera camera)
        {
            if (card == null || camera == null)
            {
                return;
            }

            var away = card.position - camera.transform.position;
            if (away.sqrMagnitude > 0.01f)
            {
                card.rotation = Quaternion.LookRotation(away);
            }
        }
    }
}

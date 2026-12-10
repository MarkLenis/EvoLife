using System.Collections.Generic;
using UnityEngine;

namespace EvoLife.Presentation
{
    /// <summary>Small retained particle pool used by demo-only presentation adapters.</summary>
    public static class PresentationParticleFactory
    {
        static readonly Dictionary<int, Material> Materials = new Dictionary<int, Material>();
        static Material billboardTemplate;

        public static ParticleSystem Create(
            Transform parent,
            string name,
            Color color,
            float rate,
            float lifetime,
            float speed,
            float size,
            float radius,
            int maxParticles = 240,
            bool rise = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var particles = go.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.65f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.55f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.55f, size);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.3f));
            main.maxParticles = maxParticles;
            main.gravityModifier = rise ? -0.035f : 0.045f;

            var emission = particles.emission;
            emission.rateOverTime = rate;

            var shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            shape.radiusThickness = 1f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            // Unity requires x/y/z velocity curves to use the same curve mode. Leaving
            // x/z at their default Constant while y uses TwoConstants floods player logs.
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = rise ? new ParticleSystem.MinMaxCurve(0.25f, 0.85f) : new ParticleSystem.MinMaxCurve(-0.25f, 0.08f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var colorLife = particles.colorOverLifetime;
            colorLife.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(color.a, 0.12f), new GradientAlphaKey(0f, 1f) });
            colorLife.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = MaterialFor(color);
            return particles;
        }

        public static void SetPlaying(GameObject group, bool playing)
        {
            if (group == null)
            {
                return;
            }

            if (!playing)
            {
                var stopped = group.GetComponentsInChildren<ParticleSystem>(true);
                for (var i = 0; i < stopped.Length; i++)
                {
                    stopped[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }

                group.SetActive(false);
                return;
            }

            group.SetActive(true);
            var systems = group.GetComponentsInChildren<ParticleSystem>(true);
            for (var i = 0; i < systems.Length; i++)
            {
                var renderer = systems[i].GetComponent<ParticleSystemRenderer>();
                if (renderer != null && renderer.sharedMaterial == null)
                {
                    renderer.sharedMaterial = MaterialFor(Color.white);
                }

                systems[i].Clear(true);
                systems[i].Play(true);
            }
        }

        public static void Burst(ParticleSystem particles, int count)
        {
            if (particles == null || count <= 0) return;
            particles.gameObject.SetActive(true);
            particles.Emit(count);
        }

        static Material MaterialFor(Color color)
        {
            var key = ColorUtility.ToHtmlStringRGBA(color).GetHashCode();
            if (Materials.TryGetValue(key, out var material) && material != null)
            {
                return material;
            }

            if (billboardTemplate == null)
            {
                billboardTemplate = Resources.Load<Material>("Presentation/ParticleBillboard");
            }

            if (billboardTemplate != null)
            {
                material = new Material(billboardTemplate)
                {
                    name = "EvoLifeParticle_" + key,
                    hideFlags = HideFlags.HideAndDontSave,
                    color = Color.white
                };
                Materials[key] = material;
                return material;
            }

            material = PresentationMaterials.ForParticles(color);
            Materials[key] = material;
            return material;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace EvoLife.Presentation
{
    public enum CreatureVfxKind : byte
    {
        Spawn,
        Dust,
        Eat,
        Drink,
        Attack,
        Hit,
        Death,
        Birth,
        Departure,
        Avoidance,
        Sick
    }

    /// <summary>A bounded pool shared by every animal instead of three systems per creature.</summary>
    public sealed class CreatureVfxPool : MonoBehaviour
    {
        const int DefaultCapacity = 56;
        static CreatureVfxPool instance;
        readonly List<PooledEffect> effects = new List<PooledEffect>(DefaultCapacity);

        public static CreatureVfxPool Instance
        {
            get
            {
                if (instance != null) return instance;
                instance = FindFirstObjectByType<CreatureVfxPool>();
                if (instance != null) return instance;
                var runtime = GameObject.Find("Runtime/VFX") ?? GameObject.Find("RuntimeVFX");
                var host = runtime != null ? runtime : new GameObject("RuntimeVFX");
                instance = host.AddComponent<CreatureVfxPool>();
                return instance;
            }
        }

        public int Capacity => effects.Count;

        void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            Prewarm(DefaultCapacity);
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        public void Prewarm(int capacity)
        {
            if (Application.isBatchMode) return;
            while (effects.Count < Mathf.Max(1, capacity))
            {
                var particles = PresentationParticleFactory.Create(
                    transform,
                    "CreatureVfx_" + effects.Count,
                    Color.white,
                    0f,
                    0.7f,
                    1f,
                    0.1f,
                    0.35f,
                    32,
                    true);
                particles.gameObject.SetActive(false);
                effects.Add(new PooledEffect(particles));
            }
        }

        public void Play(CreatureVfxKind kind, Vector3 position, int count = 0)
        {
            if (Application.isBatchMode) return;
            if (effects.Count == 0) Prewarm(DefaultCapacity);
            var effect = Acquire();
            Configure(effect.Particles, kind, out var lifetime, out var defaultCount);
            effect.Particles.transform.position = position;
            effect.Particles.gameObject.SetActive(true);
            effect.Particles.Clear(true);
            effect.Particles.Emit(count > 0 ? count : defaultCount);
            effect.AvailableAt = Time.unscaledTime + lifetime + 0.15f;
        }

        PooledEffect Acquire()
        {
            var best = effects[0];
            for (var i = 0; i < effects.Count; i++)
            {
                if (effects[i].AvailableAt <= Time.unscaledTime) return effects[i];
                if (effects[i].AvailableAt < best.AvailableAt) best = effects[i];
            }
            return best;
        }

        static void Configure(
            ParticleSystem particles,
            CreatureVfxKind kind,
            out float lifetime,
            out int count)
        {
            Color color;
            float speed;
            float size;
            bool rise;
            switch (kind)
            {
                case CreatureVfxKind.Dust:
                    color = new Color(0.48f, 0.37f, 0.24f, 0.45f); lifetime = 0.5f; speed = 0.45f; size = 0.12f; count = 3; rise = false; break;
                case CreatureVfxKind.Eat:
                    color = new Color(0.38f, 0.82f, 0.20f, 0.8f); lifetime = 0.7f; speed = 0.75f; size = 0.09f; count = 7; rise = true; break;
                case CreatureVfxKind.Drink:
                    color = new Color(0.22f, 0.67f, 1f, 0.72f); lifetime = 0.55f; speed = 0.35f; size = 0.13f; count = 8; rise = false; break;
                case CreatureVfxKind.Attack:
                    color = new Color(1f, 0.34f, 0.08f, 0.9f); lifetime = 0.32f; speed = 1.8f; size = 0.12f; count = 7; rise = false; break;
                case CreatureVfxKind.Hit:
                    color = new Color(1f, 0.10f, 0.06f, 0.92f); lifetime = 0.38f; speed = 1.6f; size = 0.10f; count = 8; rise = false; break;
                case CreatureVfxKind.Death:
                    color = new Color(0.45f, 0.20f, 0.12f, 0.8f); lifetime = 1.1f; speed = 0.8f; size = 0.16f; count = 16; rise = true; break;
                case CreatureVfxKind.Birth:
                    color = new Color(0.55f, 0.95f, 0.72f, 0.86f); lifetime = 1f; speed = 1f; size = 0.11f; count = 14; rise = true; break;
                case CreatureVfxKind.Departure:
                    color = new Color(0.36f, 0.76f, 1f, 0.8f); lifetime = 0.9f; speed = 1.2f; size = 0.13f; count = 14; rise = true; break;
                case CreatureVfxKind.Avoidance:
                    color = new Color(1f, 0.72f, 0.22f, 0.65f); lifetime = 0.35f; speed = 0.65f; size = 0.08f; count = 3; rise = true; break;
                case CreatureVfxKind.Sick:
                    color = new Color(0.62f, 0.92f, 0.18f, 0.78f); lifetime = 0.85f; speed = 0.42f; size = 0.11f; count = 5; rise = true; break;
                default:
                    color = new Color(0.55f, 0.9f, 1f, 0.75f); lifetime = 0.75f; speed = 1f; size = 0.1f; count = 5; rise = true; break;
            }

            var main = particles.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.65f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.55f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.65f, size);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.25f));
            main.gravityModifier = rise ? -0.03f : 0.06f;
            var velocity = particles.velocityOverLifetime;
            velocity.y = rise
                ? new ParticleSystem.MinMaxCurve(0.2f, 0.75f)
                : new ParticleSystem.MinMaxCurve(-0.15f, 0.12f);
        }

        sealed class PooledEffect
        {
            public PooledEffect(ParticleSystem particles) => Particles = particles;
            public ParticleSystem Particles { get; }
            public float AvailableAt { get; set; }
        }
    }
}

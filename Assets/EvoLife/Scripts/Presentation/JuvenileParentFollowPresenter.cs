using System.Collections.Generic;
using UnityEngine;
using EvoLife.Common;
using EvoLife.Creatures;
using EvoLife.Simulation;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Brief presentation-only nudge toward a parent after birth so juveniles read as offspring.
    /// </summary>
    public sealed class JuvenileParentFollowPresenter : MonoBehaviour
    {
        const float FollowSeconds = 12f;
        const float FollowStrength = 0.18f;

        CreatureIdentity identity;
        CreatureVitals vitals;
        CreatureLifecycleHub lifecycleHub;
        readonly List<GameObject> liveBuffer = new List<GameObject>(64);
        float followUntil;
        bool resolved;

        void Awake()
        {
            identity = GetComponent<CreatureIdentity>();
            vitals = GetComponent<CreatureVitals>();
        }

        public void BindLifecycle(CreatureLifecycleHub hub) => lifecycleHub = hub;

        void Update()
        {
            if (resolved || identity == null || vitals == null || !vitals.IsAlive || identity.Generation <= 0)
            {
                return;
            }

            if (followUntil <= 0f)
            {
                followUntil = Time.time + FollowSeconds;
            }

            if (Time.time >= followUntil)
            {
                resolved = true;
                return;
            }

            ApplyFollow();
        }

        void ApplyFollow()
        {
            if (lifecycleHub == null)
            {
                lifecycleHub = FindObjectOfType<CreatureLifecycleHub>();
            }

            if (lifecycleHub == null)
            {
                return;
            }

            var parentId = identity.ParentA ?? identity.ParentB;
            if (!parentId.HasValue)
            {
                resolved = true;
                return;
            }

            lifecycleHub.CopyLiveInstances(liveBuffer);
            Transform parent = null;
            for (var i = 0; i < liveBuffer.Count; i++)
            {
                var instance = liveBuffer[i];
                if (instance == null)
                {
                    continue;
                }

                var other = instance.GetComponent<CreatureIdentity>();
                if (other != null && other.Id == parentId.Value)
                {
                    parent = instance.transform;
                    break;
                }
            }

            if (parent == null)
            {
                return;
            }

            var offset = parent.position - transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude < 0.04f)
            {
                return;
            }

            transform.position += offset.normalized * (FollowStrength * Time.deltaTime);
        }
    }
}

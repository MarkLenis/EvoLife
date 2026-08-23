using UnityEngine;
using EvoLife.Creatures;

namespace EvoLife.Training
{
    /// <summary>
    /// Training-only lifetime cleanup. The simulation catalog records the death first;
    /// destruction happens at the end of the frame and training respawn supplies a new agent.
    /// </summary>
    public sealed class TrainingCreatureCleanup : MonoBehaviour
    {
        CreatureVitals vitals;
        bool closing;

        void Awake()
        {
            vitals = GetComponent<CreatureVitals>();
            if (vitals != null)
            {
                vitals.Died += OnDied;
            }
        }

        void OnDestroy()
        {
            if (vitals != null)
            {
                vitals.Died -= OnDied;
            }
        }

        void OnDied(CreatureDiedEventArgs _)
        {
            if (closing)
            {
                return;
            }

            closing = true;
            Destroy(gameObject);
        }
    }
}

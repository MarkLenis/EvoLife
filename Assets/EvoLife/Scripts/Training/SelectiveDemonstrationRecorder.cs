#if EVOLIFE_MLAGENTS
using UnityEngine;
using Unity.MLAgents.Demonstrations;
using EvoLife.AI;
using EvoLife.Common;
using EvoLife.Creatures;

namespace EvoLife.Training
{
    /// <summary>
    /// Claims exactly one live agent per role for demonstration recording. Adding a
    /// DemonstrationRecorder to the spawn template records every clone and can create
    /// hundreds of files, so selection happens only after a live clone is enabled.
    /// </summary>
    [DefaultExecutionOrder(-850)]
    public sealed class SelectiveDemonstrationRecorder : MonoBehaviour
    {
        static SelectiveDemonstrationRecorder herbivoreOwner;
        static SelectiveDemonstrationRecorder predatorOwner;

        [SerializeField] CreatureRole role;
        [SerializeField] string demonstrationName;
        [SerializeField] string demonstrationDirectory;
        [SerializeField] int steps;
        bool claimed;
        CreatureVitals vitals;

        public void Configure(CreatureRole creatureRole, string name, string directory, int stepCount)
        {
            role = creatureRole;
            demonstrationName = name;
            demonstrationDirectory = directory;
            steps = Mathf.Max(100, stepCount);
        }

        void Update()
        {
            if (claimed)
            {
                KeepSelectedAgentAlive();
                return;
            }
            if (!isActiveAndEnabled || GetComponent<EvoLifeCreatureAgent>() == null) return;
            var owner = role == CreatureRole.Predator ? predatorOwner : herbivoreOwner;
            if (owner != null) return;

            claimed = true;
            if (role == CreatureRole.Predator) predatorOwner = this;
            else herbivoreOwner = this;

            var recorder = gameObject.AddComponent<DemonstrationRecorder>();
            recorder.Record = true;
            recorder.NumStepsToRecord = steps;
            recorder.DemonstrationName = demonstrationName;
            recorder.DemonstrationDirectory = demonstrationDirectory;
            Debug.Log("EvoLife demonstration recording started: " + demonstrationName + " steps=" + steps);
        }

        void KeepSelectedAgentAlive()
        {
            if (vitals == null) vitals = GetComponent<CreatureVitals>();
            if (vitals == null || !vitals.IsAlive) return;
            var nearDeath = vitals.Health < vitals.MaxHealth * 0.3f
                || vitals.Hunger > vitals.MaxHunger * 0.94f
                || vitals.Thirst > vitals.MaxThirst * 0.94f
                || vitals.Energy < vitals.MaxEnergy * 0.06f
                || vitals.Age > vitals.MaxAge * 0.92f;
            if (nearDeath) vitals.Reinitialize();
        }

        void OnDisable()
        {
            if (!claimed) return;
            if (role == CreatureRole.Predator && predatorOwner == this) predatorOwner = null;
            if (role != CreatureRole.Predator && herbivoreOwner == this) herbivoreOwner = null;
        }
    }
}
#endif

using System.Collections.Generic;
using UnityEngine;
using EvoLife.Common;

namespace EvoLife.Simulation
{
    /// <summary>
    /// Tracks living creatures by role. Spawning/despawning notify this component.
    /// </summary>
    public sealed class PopulationTracker : MonoBehaviour, IPopulationSnapshot,
        IPopulationInterventionSnapshot, ISpeciesPopulationSnapshot
    {
        readonly HashSet<CreatureId> herbivores = new HashSet<CreatureId>();
        readonly HashSet<CreatureId> predators = new HashSet<CreatureId>();
        readonly Dictionary<CreatureId, PopulationMember> members = new Dictionary<CreatureId, PopulationMember>();
        readonly Dictionary<string, SpeciesTotals> speciesTotals = new Dictionary<string, SpeciesTotals>();
        readonly List<SpeciesPopulationSnapshot> speciesSnapshot = new List<SpeciesPopulationSnapshot>();
        int births;
        int deaths;
        int added;
        int removed;

        public int HerbivoreCount => herbivores.Count;
        public int PredatorCount => predators.Count;
        public int TotalAlive => herbivores.Count + predators.Count;
        public int Births => births;
        public int Deaths => deaths;
        public int Added => added;
        public int Removed => removed;
        public IReadOnlyList<SpeciesPopulationSnapshot> Species
        {
            get
            {
                speciesSnapshot.Clear();
                foreach (var pair in speciesTotals)
                {
                    var value = pair.Value;
                    speciesSnapshot.Add(new SpeciesPopulationSnapshot(
                        pair.Key, value.Role, value.Alive, value.Births, value.Deaths, value.Added, value.Removed));
                }

                speciesSnapshot.Sort((left, right) => string.Compare(
                    left.SpeciesId, right.SpeciesId, System.StringComparison.OrdinalIgnoreCase));
                return speciesSnapshot;
            }
        }

        public int CountFor(CreatureRole role)
        {
            switch (role)
            {
                case CreatureRole.Herbivore:
                    return HerbivoreCount;
                case CreatureRole.Predator:
                    return PredatorCount;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(role), role, "Unhandled CreatureRole.");
            }
        }

        public void Register(CreatureId id, CreatureRole role) => Register(id, role, role.ToString(), false);

        public void Register(CreatureId id, CreatureRole role, string speciesId, bool intervention)
        {
            var wasAlive = herbivores.Contains(id) || predators.Contains(id);
            if (role == CreatureRole.Predator)
            {
                predators.Add(id);
                herbivores.Remove(id);
            }
            else
            {
                herbivores.Add(id);
                predators.Remove(id);
            }

            if (!wasAlive)
            {
                var key = NormalizeSpecies(speciesId, role);
                members[id] = new PopulationMember(key, role);
                var totals = GetSpeciesTotals(key, role);
                totals.Alive++;
                if (intervention)
                {
                    added++;
                    totals.Added++;
                }
                else
                {
                    births++;
                    totals.Births++;
                }
            }
        }

        public void Unregister(CreatureId id) => Unregister(id, false);

        public void UnregisterIntervention(CreatureId id) => Unregister(id, true);

        void Unregister(CreatureId id, bool intervention)
        {
            var wasAlive = herbivores.Remove(id) | predators.Remove(id);
            if (wasAlive)
            {
                if (members.TryGetValue(id, out var member))
                {
                    var totals = GetSpeciesTotals(member.SpeciesId, member.Role);
                    totals.Alive = Mathf.Max(0, totals.Alive - 1);
                    if (intervention) totals.Removed++;
                    else totals.Deaths++;
                }

                members.Remove(id);
                if (intervention) removed++;
                else deaths++;
            }
        }

        SpeciesTotals GetSpeciesTotals(string speciesId, CreatureRole role)
        {
            if (!speciesTotals.TryGetValue(speciesId, out var totals))
            {
                totals = new SpeciesTotals { Role = role };
                speciesTotals.Add(speciesId, totals);
            }

            return totals;
        }

        static string NormalizeSpecies(string speciesId, CreatureRole role) =>
            string.IsNullOrWhiteSpace(speciesId) ? role.ToString() : speciesId.Trim();

        readonly struct PopulationMember
        {
            public PopulationMember(string speciesId, CreatureRole role)
            {
                SpeciesId = speciesId;
                Role = role;
            }

            public string SpeciesId { get; }
            public CreatureRole Role { get; }
        }

        sealed class SpeciesTotals
        {
            public CreatureRole Role;
            public int Alive;
            public int Births;
            public int Deaths;
            public int Added;
            public int Removed;
        }
    }
}

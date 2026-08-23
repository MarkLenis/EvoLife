using System.Collections.Generic;

namespace EvoLife.Common
{
    /// <summary>
    /// Population counters exposed for analytics and UI without coupling to spawn logic.
    /// Births/deaths are cumulative registrations/unregistrations for the run.
    /// </summary>
    public interface IPopulationSnapshot
    {
        int HerbivoreCount { get; }
        int PredatorCount { get; }
        int TotalAlive { get; }
        int Births { get; }
        int Deaths { get; }
    }

    /// <summary>Optional intervention counters kept separate from biological births/deaths.</summary>
    public interface IPopulationInterventionSnapshot
    {
        int Added { get; }
        int Removed { get; }
    }

    public readonly struct SpeciesPopulationSnapshot
    {
        public SpeciesPopulationSnapshot(
            string speciesId,
            CreatureRole role,
            int alive,
            int births,
            int deaths,
            int added,
            int removed)
        {
            SpeciesId = speciesId;
            Role = role;
            Alive = alive;
            Births = births;
            Deaths = deaths;
            Added = added;
            Removed = removed;
        }

        public string SpeciesId { get; }
        public CreatureRole Role { get; }
        public int Alive { get; }
        public int Births { get; }
        public int Deaths { get; }
        public int Added { get; }
        public int Removed { get; }
    }

    /// <summary>Optional per-species population history for dashboards.</summary>
    public interface ISpeciesPopulationSnapshot
    {
        IReadOnlyList<SpeciesPopulationSnapshot> Species { get; }
    }

    public interface ICarcassCensus
    {
        int ActiveCarcasses { get; }
    }

    public interface IDeathCauseCensus
    {
        IReadOnlyDictionary<DeathCause, int> DeathsByCause { get; }
    }
}

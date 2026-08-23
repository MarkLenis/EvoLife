using System;
using System.Globalization;
using EvoLife.Common;

namespace EvoLife.UI
{
    public enum DemoChapter
    {
        LivingEcosystem = 0,
        AnimalIntelligence = 1,
        EvolutionInAction = 2,
        DisturbanceExperiment = 3,
        RunSummary = 4
    }

    public static class DemoChapterFlow
    {
        public static DemoChapter Next(DemoChapter current) => current >= DemoChapter.RunSummary
            ? DemoChapter.RunSummary : (DemoChapter)((int)current + 1);
        public static DemoChapter Previous(DemoChapter current) => current <= DemoChapter.LivingEcosystem
            ? DemoChapter.LivingEcosystem : (DemoChapter)((int)current - 1);
    }

    public sealed class DemoRunSnapshot
    {
        public float SimulationTime;
        public int Prey;
        public int Predators;
        public int Births;
        public int Deaths;
        public int Carcasses;
        public float PlantFood;
        public float PlantAbundance;

        public static DemoRunSnapshot Capture(
            float time,
            IPopulationSnapshot population,
            IReadOnlyResourceCensus resources,
            ICarcassCensus carcasses)
        {
            return new DemoRunSnapshot
            {
                SimulationTime = time,
                Prey = population != null ? population.HerbivoreCount : 0,
                Predators = population != null ? population.PredatorCount : 0,
                Births = population != null ? population.Births : 0,
                Deaths = population != null ? population.Deaths : 0,
                Carcasses = carcasses != null ? carcasses.ActiveCarcasses : 0,
                PlantFood = resources != null ? resources.TotalPlantFoodRemaining : 0f,
                PlantAbundance = resources != null ? resources.PlantAbundance : 0f
            };
        }
    }

    public sealed class DemoEventImpactModel
    {
        public int PreyDelta;
        public int PredatorDelta;
        public int BirthDelta;
        public int DeathDelta;
        public int CarcassDelta;
        public float PlantFoodDelta;
    }

    public static class DemoEventImpactPresenter
    {
        public static DemoEventImpactModel Compare(DemoRunSnapshot baseline, DemoRunSnapshot current)
        {
            baseline = baseline ?? new DemoRunSnapshot();
            current = current ?? new DemoRunSnapshot();
            return new DemoEventImpactModel
            {
                PreyDelta = current.Prey - baseline.Prey,
                PredatorDelta = current.Predators - baseline.Predators,
                BirthDelta = current.Births - baseline.Births,
                DeathDelta = current.Deaths - baseline.Deaths,
                CarcassDelta = current.Carcasses - baseline.Carcasses,
                PlantFoodDelta = current.PlantFood - baseline.PlantFood
            };
        }

        public static string Format(DemoEventImpactModel model)
        {
            model = model ?? new DemoEventImpactModel();
            return "Plant food " + Signed(model.PlantFoodDelta, "0")
                + "   Prey " + Signed(model.PreyDelta)
                + "   Predators " + Signed(model.PredatorDelta) + "\n"
                + "Births " + Signed(model.BirthDelta)
                + "   Deaths " + Signed(model.DeathDelta)
                + "   Carcasses " + Signed(model.CarcassDelta);
        }

        static string Signed(int value) => value >= 0 ? "+" + value : value.ToString(CultureInfo.InvariantCulture);
        static string Signed(float value, string format) => value >= 0f
            ? "+" + value.ToString(format, CultureInfo.InvariantCulture)
            : value.ToString(format, CultureInfo.InvariantCulture);
    }

    public static class AnimalStoryPresenter
    {
        public static float InterestScore(
            IReadOnlyVitalState vitals,
            IReadOnlyAnimalIntent intent,
            IReadOnlyThreatResponse threat)
        {
            if (vitals == null || !vitals.IsAlive) return float.MinValue;
            var score = Ratio(vitals.Thirst, vitals.MaxThirst) + Ratio(vitals.Hunger, vitals.MaxHunger);
            if (threat != null && threat.HasThreat) score += 3f;
            if (intent != null && intent.Intent != AnimalIntentKind.Patrol) score += 2f;
            return score;
        }

        public static string Explain(SelectedCreatureSnapshot selected)
        {
            if (selected == null || !selected.HasSelection) return "Waiting for a living animal to follow.";
            var vitals = selected.Vitals;
            var intent = selected.Intent != null ? selected.Intent.Intent : AnimalIntentKind.Patrol;
            var thirst = Ratio(vitals != null ? vitals.Thirst : 0f, vitals != null ? vitals.MaxThirst : 0f);
            var hunger = Ratio(vitals != null ? vitals.Hunger : 0f, vitals != null ? vitals.MaxHunger : 0f);
            var energy = Ratio(vitals != null ? vitals.Energy : 0f, vitals != null ? vitals.MaxEnergy : 0f);
            switch (intent)
            {
                case AnimalIntentKind.Drink: return "Thirst is " + Percent(thirst) + ", so it is travelling to water.";
                case AnimalIntentKind.Forage: return "Hunger is " + Percent(hunger) + ", so it is searching for plant food.";
                case AnimalIntentKind.Feed: return "It found food and is replenishing energy.";
                case AnimalIntentKind.Flee: return selected.Threat != null
                    ? "A predator is " + selected.Threat.ThreatDistance.ToString("0.0", CultureInfo.InvariantCulture) + "m away, so it chose a safer escape route."
                    : "It detected danger and is fleeing.";
                case AnimalIntentKind.Regroup: return "It is moving back toward the safety of its group.";
                case AnimalIntentKind.Migrate: return "Seasonal conditions are pulling the herd toward a new biome.";
                case AnimalIntentKind.Rest: return "Energy is " + Percent(energy) + ", so it is resting.";
                case AnimalIntentKind.Stalk: return "It detected vulnerable prey and is approaching carefully.";
                case AnimalIntentKind.Chase: return "Prey is in range, so it committed to a chase.";
                case AnimalIntentKind.Attack: return "It is close enough to attempt an attack.";
                case AnimalIntentKind.Reproduce: return "Its needs are stable and a compatible mate is nearby.";
                default: return "Immediate needs are stable, so it is patrolling its home range.";
            }
        }

        public static string TargetLabel(SelectedCreatureSnapshot selected)
        {
            if (selected?.Intent == null || !selected.Intent.HasGoal) return "none";
            switch (selected.Intent.Intent)
            {
                case AnimalIntentKind.Drink: return "water source";
                case AnimalIntentKind.Forage: return "plant patch";
                case AnimalIntentKind.Feed: return "food";
                case AnimalIntentKind.Flee: return "safe route";
                case AnimalIntentKind.Stalk:
                case AnimalIntentKind.Chase:
                case AnimalIntentKind.Attack: return "prey animal";
                case AnimalIntentKind.Reproduce: return "mate";
                default: return "navigation goal";
            }
        }

        static float Ratio(float value, float max) => max > 0f ? Math.Max(0f, Math.Min(1f, value / max)) : 0f;
        static string Percent(float value) => (value * 100f).ToString("0", CultureInfo.InvariantCulture) + "%";
    }

    public static class LineageComparisonPresenter
    {
        static readonly string[] Names =
        {
            CanonicalTraitNames.BodySize,
            CanonicalTraitNames.BaseMovementSpeed,
            CanonicalTraitNames.MetabolismRate,
            CanonicalTraitNames.VisionRange
        };
        static readonly string[] Labels = { "Body size", "Speed", "Metabolism", "Vision" };

        public static string Build(
            SelectedCreatureSnapshot child,
            IReadOnlyGenomeTraits parentA,
            IReadOnlyGenomeTraits parentB)
        {
            if (child?.Genome == null) return "Trait data unavailable.";
            var result = "Child compared with parent average\n";
            for (var i = 0; i < Names.Length; i++)
            {
                if (!child.Genome.TryGetTrait(Names[i], out var childValue)) continue;
                var sum = 0f; var count = 0;
                if (parentA != null && parentA.TryGetTrait(Names[i], out var a)) { sum += a; count++; }
                if (parentB != null && parentB.TryGetTrait(Names[i], out var b)) { sum += b; count++; }
                var parent = count > 0 ? sum / count : childValue;
                var delta = childValue - parent;
                var arrow = Math.Abs(delta) < 0.005f ? "=" : delta > 0f ? "▲" : "▼";
                result += Labels[i] + "  " + arrow + " "
                    + (delta >= 0f ? "+" : "") + delta.ToString("0.00", CultureInfo.InvariantCulture) + "\n";
            }
            return result.TrimEnd();
        }
    }
}

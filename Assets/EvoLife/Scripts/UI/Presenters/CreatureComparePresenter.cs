using System.Globalization;
using System.Text;
using EvoLife.Common;

namespace EvoLife.UI
{
    public sealed class CreatureCompareModel
    {
        public bool HasComparison;
        public string Title;
        public string Body;
    }

    /// <summary>Side-by-side vitals and genome deltas for two selected animals.</summary>
    public static class CreatureComparePresenter
    {
        public static CreatureCompareModel Build(
            SelectedCreatureSnapshot primary,
            SelectedCreatureSnapshot secondary)
        {
            if (primary == null || !primary.HasSelection || secondary == null || !secondary.HasSelection)
            {
                return new CreatureCompareModel { HasComparison = false };
            }

            var idA = primary.Identity != null ? primary.Identity.Id.Value : 0;
            var idB = secondary.Identity != null ? secondary.Identity.Id.Value : 0;
            var builder = new StringBuilder(640);
            AppendVitals(builder, "A", primary);
            AppendVitals(builder, "B", secondary);
            builder.AppendLine();
            AppendTraitDeltas(builder, primary.Genome, secondary.Genome);
            return new CreatureCompareModel
            {
                HasComparison = true,
                Title = "Compare #" + idA.ToString(CultureInfo.InvariantCulture)
                    + " vs #" + idB.ToString(CultureInfo.InvariantCulture),
                Body = builder.ToString()
            };
        }

        static void AppendVitals(StringBuilder builder, string label, SelectedCreatureSnapshot snapshot)
        {
            var vitals = snapshot.Vitals;
            builder.Append(label);
            builder.Append(": ");
            if (vitals == null)
            {
                builder.AppendLine(CreatureHudPresenter.Unavailable);
                return;
            }

            builder.Append("HP ");
            builder.Append(Format(vitals.Health, vitals.MaxHealth));
            builder.Append("  H ");
            builder.Append(Format(vitals.Hunger, vitals.MaxHunger));
            builder.Append("  T ");
            builder.Append(Format(vitals.Thirst, vitals.MaxThirst));
            builder.Append("  E ");
            builder.AppendLine(Format(vitals.Energy, vitals.MaxEnergy));
        }

        static void AppendTraitDeltas(StringBuilder builder, IReadOnlyGenomeTraits a, IReadOnlyGenomeTraits b)
        {
            var traitsA = CreatureInspectorPresenter.BuildTraits(a);
            var traitsB = CreatureInspectorPresenter.BuildTraits(b);
            builder.AppendLine("Genome Δ (A − B):");
            for (var i = 0; i < traitsA.Length && i < traitsB.Length; i++)
            {
                if (!traitsA[i].Found || !traitsB[i].Found)
                {
                    continue;
                }

                if (!float.TryParse(
                        traitsA[i].Value,
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out var valueA)
                    || !float.TryParse(
                        traitsB[i].Value,
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out var valueB))
                {
                    continue;
                }

                var delta = valueA - valueB;
                if (MathfAbs(delta) < 0.001f)
                {
                    continue;
                }

                builder.Append("  ");
                builder.Append(CanonicalTraitNames.FormatLabel(traitsA[i].Name));
                builder.Append(": ");
                builder.Append(delta.ToString("+0.###;-0.###;0", CultureInfo.InvariantCulture));
                builder.AppendLine();
            }
        }

        static string Format(float current, float max)
        {
            if (max <= 0f)
            {
                return current.ToString("0", CultureInfo.InvariantCulture);
            }

            return current.ToString("0", CultureInfo.InvariantCulture)
                + "/"
                + max.ToString("0", CultureInfo.InvariantCulture);
        }

        static float MathfAbs(float value) => value < 0f ? -value : value;
    }
}

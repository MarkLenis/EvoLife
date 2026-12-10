using System.Collections.Generic;
using System.Globalization;
using EvoLife.Common;
using UnityEngine;

namespace EvoLife.UI
{
    public enum HudMeterPolarity
    {
        HigherIsBetter,
        LowerIsBetter,
        Neutral
    }

    public enum HudMeterSeverity
    {
        Unknown,
        Good,
        Caution,
        Critical,
        Neutral
    }

    public sealed class HudMeter
    {
        public string Label;
        public string Value;
        public float Fill;
        public bool HasValue;
        public HudMeterPolarity Polarity;
        public HudMeterSeverity Severity;
    }

    public sealed class HudFact
    {
        public string Label;
        public string Value;
    }

    public sealed class CreatureHudModel
    {
        public bool HasSelection;
        public string EmptyReason;
        public string Title;
        public string Subtitle;
        public string TypeLabel;
        public CreatureRole Role;
        public bool IsAlive;
        public string StatusLine;
        public HudMeter[] Meters;
        public HudFact[] Facts;
        public HudFact[] GenomeFacts;
    }

    public sealed class CreatureHudInputs
    {
        public SelectedCreatureSnapshot Selection;

        /// <summary>Length of one simulated day. Zero or less reports ages in seconds.</summary>
        public float DayDurationSeconds;
    }

    /// <summary>
    /// Builds the player-facing creature card: identity, an icon role, need meters and
    /// supporting facts. Formatting only — it reads the same read-only contracts the
    /// debug inspector uses and owns no biology.
    /// </summary>
    public static class CreatureHudPresenter
    {
        public const string NoSelection = "Click an animal to inspect it.";
        public const string SelectionLost = "That animal is gone.";
        public const string Unavailable = CreatureInspectorPresenter.Unavailable;
        public const float CriticalDepletionFill = 0.8f;
        public const float CautionDepletionFill = 0.55f;

        public static CreatureHudModel Build(CreatureHudInputs inputs)
        {
            var snapshot = inputs != null ? inputs.Selection : null;
            if (snapshot == null || !snapshot.HasSelection || snapshot.HostDestroyed)
            {
                return Empty(snapshot != null && snapshot.HostDestroyed ? SelectionLost : NoSelection);
            }

            var dayLength = inputs.DayDurationSeconds;
            var vitals = snapshot.Vitals;
            var identity = snapshot.Identity;
            var role = identity != null ? identity.Role : CreatureRole.Herbivore;
            var alive = vitals == null || vitals.IsAlive;

            var model = new CreatureHudModel
            {
                HasSelection = true,
                EmptyReason = "",
                Title = FormatTitle(identity),
                TypeLabel = identity != null ? FormatRole(role) : Unavailable,
                Role = role,
                IsAlive = alive,
                Subtitle = FormatSubtitle(snapshot, role, alive),
                StatusLine = FormatStatusLine(snapshot),
                Meters = BuildMeters(vitals, dayLength, snapshot),
                Facts = BuildBehaviorFacts(snapshot),
                GenomeFacts = BuildGenomeFacts(snapshot)
            };
            return model;
        }

        public static HudMeter[] BuildMeters(
            IReadOnlyVitalState vitals,
            float dayDurationSeconds,
            SelectedCreatureSnapshot snapshot = null)
        {
            return new[]
            {
                Meter("Health", vitals?.Health, vitals?.MaxHealth, HudMeterPolarity.HigherIsBetter),
                Meter("Hunger", vitals?.Hunger, vitals?.MaxHunger, HudMeterPolarity.LowerIsBetter),
                Meter("Thirst", vitals?.Thirst, vitals?.MaxThirst, HudMeterPolarity.LowerIsBetter),
                Meter("Energy", vitals?.Energy, vitals?.MaxEnergy, HudMeterPolarity.HigherIsBetter),
                AgeMeter(vitals, dayDurationSeconds, snapshot)
            };
        }

        /// <summary>Formats a simulation-time duration as days when a day length is known.</summary>
        public static string FormatDuration(float seconds, float dayDurationSeconds)
        {
            if (dayDurationSeconds <= 0f)
            {
                return seconds.ToString("0.#", CultureInfo.InvariantCulture) + "s";
            }

            return (seconds / dayDurationSeconds).ToString("0.0", CultureInfo.InvariantCulture) + "d";
        }

        public static HudMeterSeverity Severity(float fill, HudMeterPolarity polarity)
        {
            if (polarity == HudMeterPolarity.Neutral)
            {
                return HudMeterSeverity.Neutral;
            }

            var depletion = polarity == HudMeterPolarity.LowerIsBetter ? fill : 1f - fill;
            if (depletion >= CriticalDepletionFill)
            {
                return HudMeterSeverity.Critical;
            }

            return depletion >= CautionDepletionFill ? HudMeterSeverity.Caution : HudMeterSeverity.Good;
        }

        static CreatureHudModel Empty(string reason)
        {
            return new CreatureHudModel
            {
                HasSelection = false,
                EmptyReason = reason,
                Title = "No animal selected",
                Subtitle = reason,
                TypeLabel = Unavailable,
                Role = CreatureRole.Herbivore,
                IsAlive = false,
                StatusLine = reason,
                Meters = BuildMeters(null, 0f),
                Facts = new HudFact[0],
                GenomeFacts = new HudFact[0]
            };
        }

        static HudMeter Meter(string label, float? current, float? max, HudMeterPolarity polarity)
        {
            if (!current.HasValue || !max.HasValue || max.Value <= 0f)
            {
                return new HudMeter
                {
                    Label = label,
                    Value = Unavailable,
                    Fill = 0f,
                    HasValue = false,
                    Polarity = polarity,
                    Severity = HudMeterSeverity.Unknown
                };
            }

            var fill = Clamp01(current.Value / max.Value);
            return new HudMeter
            {
                Label = label,
                Value = current.Value.ToString("0", CultureInfo.InvariantCulture)
                    + " / "
                    + max.Value.ToString("0", CultureInfo.InvariantCulture)
                    + "  (" + (fill * 100f).ToString("0", CultureInfo.InvariantCulture) + "%)",
                Fill = fill,
                HasValue = true,
                Polarity = polarity,
                Severity = Severity(fill, polarity)
            };
        }

        static HudMeter AgeMeter(
            IReadOnlyVitalState vitals,
            float dayDurationSeconds,
            SelectedCreatureSnapshot snapshot)
        {
            if (vitals == null || vitals.MaxAge <= 0f)
            {
                return new HudMeter
                {
                    Label = "Age",
                    Value = Unavailable,
                    Fill = 0f,
                    HasValue = false,
                    Polarity = HudMeterPolarity.Neutral,
                    Severity = HudMeterSeverity.Unknown
                };
            }

            var fill = Clamp01(vitals.Age / vitals.MaxAge);
            var stage = LifeStage(fill);
            var value = FormatDuration(vitals.Age, dayDurationSeconds)
                + " / "
                + FormatDuration(vitals.MaxAge, dayDurationSeconds)
                + "  (" + stage + ")";
            if (stage == "juvenile" && snapshot != null && snapshot.Lineage != null && snapshot.Lineage.Generation > 0)
            {
                var growth = Mathf.Clamp01(vitals.Age / 35f);
                value += "  ·  growth "
                    + Mathf.RoundToInt(growth * 100f).ToString(CultureInfo.InvariantCulture)
                    + "%";
            }

            return new HudMeter
            {
                Label = "Age",
                Value = value,
                Fill = fill,
                HasValue = true,
                Polarity = HudMeterPolarity.Neutral,
                Severity = HudMeterSeverity.Neutral
            };
        }

        public static string LifeStage(float ageFill)
        {
            if (ageFill < 0.2f)
            {
                return "juvenile";
            }

            if (ageFill < 0.7f)
            {
                return "adult";
            }

            return "elder";
        }

        static HudFact[] BuildBehaviorFacts(SelectedCreatureSnapshot snapshot)
        {
            var facts = new List<HudFact>(12);
            Add(facts, "ID", snapshot.Identity != null ? snapshot.Identity.Id.ToString() : Unavailable);
            Add(facts, "Species", snapshot.Identity != null
                ? Fallback(snapshot.Identity.SpeciesId)
                : Unavailable);
            Add(facts, "Generation", snapshot.Lineage != null
                ? snapshot.Lineage.Generation.ToString(CultureInfo.InvariantCulture)
                : Unavailable);
            Add(facts, "Parents", FormatParents(snapshot.Lineage));
            Add(facts, "Offspring", snapshot.LivingOffspringCount.HasValue
                ? snapshot.LivingOffspringCount.Value.ToString(CultureInfo.InvariantCulture)
                : Unavailable);
            Add(facts, "Doing", snapshot.Activity != null
                ? Fallback(snapshot.Activity.CurrentActivity)
                : Unavailable);
            Add(facts, "Wants", snapshot.Intent != null ? snapshot.Intent.Intent.ToString() : Unavailable);
            Add(facts, "Threat", FormatThreat(snapshot.Threat));
            Add(facts, "Brain", PolicyDisplayFormatter.FormatKind(snapshot.Policy));

            if (snapshot.Vitals != null && !snapshot.Vitals.IsAlive)
            {
                Add(facts, "Died of", snapshot.Vitals.CauseOfDeath.HasValue
                    ? DeathCauseNames.ToWireName(snapshot.Vitals.CauseOfDeath.Value)
                    : DeathCauseNames.ToWireName(DeathCause.Unknown));
            }

            return facts.ToArray();
        }

        static HudFact[] BuildGenomeFacts(SelectedCreatureSnapshot snapshot)
        {
            var facts = new List<HudFact>(12);
            var traits = CreatureInspectorPresenter.BuildTraits(snapshot.Genome);
            Add(facts, "Count", traits.Length.ToString(CultureInfo.InvariantCulture));
            for (var i = 0; i < traits.Length; i++)
            {
                Add(facts, CanonicalTraitNames.FormatLabel(traits[i].Name), traits[i].Value);
            }

            return facts.ToArray();
        }

        static HudFact[] BuildFacts(SelectedCreatureSnapshot snapshot, float dayDurationSeconds)
        {
            var facts = new List<HudFact>(BuildBehaviorFacts(snapshot));
            facts.AddRange(BuildGenomeFacts(snapshot));
            return facts.ToArray();
        }

        static void Add(List<HudFact> facts, string label, string value) =>
            facts.Add(new HudFact { Label = label, Value = value });

        static string FormatTitle(ICreatureIdentity identity)
        {
            if (identity == null)
            {
                return Unavailable;
            }

            var species = Fallback(identity.SpeciesId);
            if (species == Unavailable)
            {
                return FormatRole(identity.Role);
            }

            return Capitalize(species) + " #" + identity.Id.Value.ToString(CultureInfo.InvariantCulture);
        }

        static string FormatSubtitle(SelectedCreatureSnapshot snapshot, CreatureRole role, bool alive)
        {
            var generation = snapshot.Lineage != null
                ? "Gen " + snapshot.Lineage.Generation.ToString(CultureInfo.InvariantCulture)
                : "Gen ?";
            return FormatRole(role) + "  ·  " + generation + "  ·  " + (alive ? "alive" : "dead");
        }

        static string FormatStatusLine(SelectedCreatureSnapshot snapshot)
        {
            var activity = snapshot.Activity != null ? Fallback(snapshot.Activity.CurrentActivity) : Unavailable;
            if (snapshot.Intent == null)
            {
                return activity;
            }

            return activity + "  →  " + snapshot.Intent.Intent;
        }

        static string FormatThreat(IReadOnlyThreatResponse threat)
        {
            if (threat == null)
            {
                return Unavailable;
            }

            if (!threat.HasThreat || threat.ThreatDistance >= float.MaxValue)
            {
                return "clear";
            }

            return threat.ThreatResponse
                + " at "
                + threat.ThreatDistance.ToString("0.0", CultureInfo.InvariantCulture) + "m";
        }

        static string FormatParents(ICreatureLineage lineage)
        {
            if (lineage == null)
            {
                return Unavailable;
            }

            if (!lineage.ParentA.HasValue && !lineage.ParentB.HasValue)
            {
                return "founder";
            }

            var a = lineage.ParentA.HasValue ? lineage.ParentA.Value.ToString() : "—";
            var b = lineage.ParentB.HasValue ? lineage.ParentB.Value.ToString() : "—";
            return a + " + " + b;
        }

        public static string FormatRole(CreatureRole role) => Capitalize(CreatureRoleNames.ToWireName(role));

        static string Capitalize(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return value;
            }

            if (value[0] >= 'a' && value[0] <= 'z')
            {
                return char.ToUpperInvariant(value[0]) + value.Substring(1);
            }

            return value;
        }

        static string Fallback(string value) => string.IsNullOrEmpty(value) ? Unavailable : value;

        static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
    }
}

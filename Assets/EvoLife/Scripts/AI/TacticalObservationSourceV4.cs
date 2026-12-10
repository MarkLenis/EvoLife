using UnityEngine;
using EvoLife.Common;
using EvoLife.Creatures;

namespace EvoLife.AI
{
    /// <summary>Appends allocation-free local tactical context to semantic-v3r2.</summary>
    public sealed class TacticalObservationSourceV4 : IObservationSource
    {
        const float OpponentRange = 40f;
        const float VelocityScale = 10f;
        const float ContactHorizonSeconds = 15f;

        readonly IObservationSource previous;
        readonly Transform owner;
        readonly CreatureIdentity identity;
        readonly ISocialGroupView group;
        readonly IReadOnlyTacticalState tactics;
        readonly TacticalNeighborSample[] opponents =
            new TacticalNeighborSample[CreatureObservationSchemaV4.OpponentCount];

        public TacticalObservationSourceV4(
            IObservationSource previousSource,
            Transform ownerTransform,
            CreatureIdentity creatureIdentity,
            ISocialGroupView socialGroup,
            IReadOnlyTacticalState tacticalState)
        {
            previous = previousSource;
            owner = ownerTransform;
            identity = creatureIdentity;
            group = socialGroup;
            tactics = tacticalState;
        }

        public int ObservationSize => CreatureObservationSchemaV4.Size;

        public void WriteObservations(float[] buffer)
        {
            if (buffer == null || buffer.Length < ObservationSize) return;
            for (var i = 0; i < buffer.Length; i++) buffer[i] = 0f;
            previous?.WriteObservations(buffer);
            if (owner == null || identity == null) return;

            var opponentRole = identity.Role == CreatureRole.Predator
                ? CreatureRole.Herbivore
                : CreatureRole.Predator;
            var count = SocialGroupMember.FindNearestRoleSamples(
                owner, identity, opponentRole, OpponentRange, opponents);
            for (var sampleIndex = 0; sampleIndex < opponents.Length; sampleIndex++)
            {
                var output = CreatureObservationSchemaV4.IndexOpponents
                    + sampleIndex * CreatureObservationSchemaV4.ValuesPerOpponent;
                if (sampleIndex >= count)
                {
                    buffer[output + 2] = 1f;
                    continue;
                }

                var sample = opponents[sampleIndex];
                var localDirection = owner.InverseTransformDirection(sample.Direction);
                var localVelocity = owner.InverseTransformDirection(sample.RelativeVelocity);
                buffer[output] = Mathf.Clamp(localDirection.x, -1f, 1f);
                buffer[output + 1] = Mathf.Clamp(localDirection.z, -1f, 1f);
                buffer[output + 2] = Mathf.Clamp01(sample.Distance / OpponentRange);
                buffer[output + 3] = Mathf.Clamp(localVelocity.x / VelocityScale, -1f, 1f);
                buffer[output + 4] = Mathf.Clamp(localVelocity.z / VelocityScale, -1f, 1f);
            }

            if (count > 0)
            {
                var nearest = opponents[0];
                var closingSpeed = -Vector3.Dot(nearest.RelativeVelocity, nearest.Direction);
                buffer[CreatureObservationSchemaV4.IndexClosingSpeed] =
                    Mathf.Clamp(closingSpeed / VelocityScale, -1f, 1f);
                buffer[CreatureObservationSchemaV4.IndexTimeToContact] = closingSpeed > 0.05f
                    ? Mathf.Clamp01(nearest.Distance / closingSpeed / ContactHorizonSeconds)
                    : 1f;
                buffer[CreatureObservationSchemaV4.IndexOpponentActivelyHunting] =
                    nearest.ActivelyHunting ? 1f : 0f;
            }
            else
            {
                buffer[CreatureObservationSchemaV4.IndexTimeToContact] = 1f;
            }

            var slot = group != null ? Mathf.Abs(group.FormationIndex) % 4 : 0;
            buffer[CreatureObservationSchemaV4.IndexFormationSlot + slot] = 1f;
            if (tactics != null)
            {
                buffer[CreatureObservationSchemaV4.IndexHuntElapsed] = Mathf.Clamp01(
                    tactics.HuntElapsedSeconds / PredationEcology.MaximumHuntBoutSeconds);
                buffer[CreatureObservationSchemaV4.IndexHuntCooldown] = Mathf.Clamp01(
                    tactics.HuntCooldownSeconds / PredationEcology.SuccessfulHuntCooldownSeconds);
            }
        }
    }
}

using NUnit.Framework;
using EvoLife.AI;

namespace EvoLife.Tests
{
    public sealed class CreatureObservationSchemaV4Tests
    {
        [Test]
        public void Contract_AppendsTwentyFourValuesWithoutMovingV3()
        {
            Assert.AreEqual(4, CreatureObservationSchemaV4.Version);
            Assert.AreEqual(1, CreatureObservationSchemaV4.SemanticRevision);
            Assert.AreEqual(72, CreatureObservationSchemaV4.LegacyCount);
            Assert.AreEqual(96, CreatureObservationSchemaV4.Size);
            Assert.AreEqual(CreatureObservationSchemaV3.Size, CreatureObservationSchemaV4.IndexOpponents);
            Assert.AreEqual(3, CreatureObservationSchemaV4.OpponentCount);
            Assert.AreEqual(5, CreatureObservationSchemaV4.ValuesPerOpponent);
            Assert.AreEqual(4, CreatureObservationSchemaV4.FormationSlotCount);
            Assert.IsNotEmpty(CreatureObservationSchemaV4.SemanticHash);
        }

        [Test]
        public void TacticalSource_WithNoSceneContext_PreservesV3AndWritesSafeDefaults()
        {
            var source = new TacticalObservationSourceV4(
                new SentinelV3Source(), null, null, null, null);
            var values = new float[CreatureObservationSchemaV4.Size];

            source.WriteObservations(values);

            Assert.AreEqual(96, source.ObservationSize);
            Assert.AreEqual(0.75f, values[0], 0.0001f);
            Assert.AreEqual(-0.25f, values[CreatureObservationSchemaV3.Size - 1], 0.0001f);
            for (var i = CreatureObservationSchemaV4.IndexOpponents; i < values.Length; i++)
                Assert.AreEqual(0f, values[i], 0.0001f);
        }

        sealed class SentinelV3Source : IObservationSource
        {
            public int ObservationSize => CreatureObservationSchemaV3.Size;

            public void WriteObservations(float[] buffer)
            {
                buffer[0] = 0.75f;
                buffer[CreatureObservationSchemaV3.Size - 1] = -0.25f;
            }
        }
    }
}

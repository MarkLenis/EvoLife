using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EvoLife.AI;
#if EVOLIFE_MLAGENTS
using Unity.MLAgents.Policies;
#endif

namespace EvoLife.Tests
{
    public sealed class EvoLifeCreatureAgentPlayModeTests
    {
        [UnityTest]
        public IEnumerator CompositeObservationSource_WritesSchemaSizedZeroVectorWhenUnbound()
        {
            var source = new CompositeObservationSource(null);
            var buffer = new float[source.ObservationSize];
            source.WriteObservations(buffer);

            Assert.AreEqual(CreatureObservationSchema.Size, source.ObservationSize);
            Assert.AreEqual(0f, buffer[0]);
            Assert.AreEqual(0f, buffer[buffer.Length - 1]);
            yield return null;
        }

#if EVOLIFE_MLAGENTS
        [UnityTest]
        public IEnumerator EvoLifeCreatureAgent_ExposesSchemaSizesWithoutTrainedModel()
        {
            var go = new GameObject("EvoLifeCreatureAgentTest");
            EvoLifeCreatureAgent agent = null;
            try
            {
                agent = go.AddComponent<EvoLifeCreatureAgent>();
                yield return null;
                Assert.NotNull(agent);
                Assert.AreEqual(CreatureObservationSchema.Size, agent.ObservationSize);
                Assert.AreEqual(31, agent.ObservationSize);
                Assert.AreEqual(CreatureActionSchema.ContinuousCount, agent.ActionSize);
                Assert.AreEqual(3, agent.ActionSize);
                Assert.AreEqual(6, agent.DiscreteBranchSize);
                Assert.AreEqual(1, agent.DiscreteBranchCount);

                var parameters = go.GetComponent<BehaviorParameters>();
                Assert.NotNull(parameters);
                Assert.AreEqual(MlAgentsBehaviorNames.Herbivore, parameters.BehaviorName);
                Assert.AreEqual(
                    CreatureObservationSchema.Size,
                    parameters.BrainParameters.VectorObservationSize);
                Assert.AreEqual(
                    CreatureActionSchema.ContinuousCount,
                    parameters.BrainParameters.ActionSpec.NumContinuousActions);
                CollectionAssert.AreEqual(
                    new[] { CreatureActionSchema.InteractionBranchSize },
                    parameters.BrainParameters.ActionSpec.BranchSizes);

                agent.SetObservationContractSize(CreatureObservationSchemaV3.Size);
                Assert.AreEqual(CreatureObservationSchemaV3.Size, agent.ObservationSize);
                Assert.AreEqual(
                    CreatureObservationSchemaV3.Size,
                    parameters.BrainParameters.VectorObservationSize,
                    "A template must advertise v3 before its observation source is bound.");

                agent.Bind(new SizedObservationSource(CreatureObservationSchemaV3.Size), null, null, null);
                Assert.AreEqual(CreatureObservationSchemaV3.Size, agent.ObservationSize);
                Assert.AreEqual(
                    CreatureObservationSchemaV3.Size,
                    parameters.BrainParameters.VectorObservationSize,
                    "Binding a v3 source must update the ML-Agents observation contract.");
            }
            finally
            {
                Object.Destroy(go);
            }
        }

        sealed class SizedObservationSource : IObservationSource
        {
            public SizedObservationSource(int size) => ObservationSize = size;
            public int ObservationSize { get; }
            public void WriteObservations(float[] buffer) { }
        }
#endif
    }
}

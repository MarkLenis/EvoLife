using EvoLife.AI;
using NUnit.Framework;

namespace EvoLife.Tests
{
    public sealed class PresentationPolicyCatalogTests
    {
        [Test]
        public void LaunchOptions_DisableHiddenAssistanceDuringEvaluation()
        {
            var showcase = new DemoLaunchOptions(DemoPolicyMode.LearnedPpo, 42, DemoLaunchPurpose.Showcase);
            var evaluation = new DemoLaunchOptions(DemoPolicyMode.LearnedPpo, 42, DemoLaunchPurpose.Evaluation);
            Assert.That(showcase.AllowsPresentationSteering, Is.True);
            Assert.That(evaluation.AllowsPresentationSteering, Is.False);
            Assert.That(evaluation.Seed, Is.EqualTo(showcase.Seed));
        }

        [Test]
        public void DefaultCatalog_UsesFrozenObservationAndActionContracts()
        {
            var catalog = UnityEngine.ScriptableObject.CreateInstance<PresentationPolicyCatalog>();
            try
            {
                Assert.That(catalog.Validate(out var error), Is.True, error);
                Assert.That(catalog.SchemaVersion, Is.EqualTo(3));
                Assert.That(catalog.ObservationSize, Is.EqualTo(72));
                Assert.That(catalog.SemanticRevision, Is.EqualTo(2));
                Assert.That(catalog.SemanticHash, Is.EqualTo(CreatureObservationSchemaV3.SemanticHash));
                Assert.That(catalog.ContinuousActionSize, Is.EqualTo(CreatureActionSchema.ContinuousCount));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(catalog);
            }
        }
    }
}

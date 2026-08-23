using EvoLife.AI;
using NUnit.Framework;
using UnityEngine;

namespace EvoLife.Tests
{
    public sealed class InteractionOutcomeTests
    {
        [Test]
        public void SuccessfulOutcome_ClearsFailureAndKeepsContactData()
        {
            var target = new GameObject("Interaction target");
            try
            {
                var contact = new Vector3(2f, 0.5f, -4f);
                var outcome = new CreatureInteractionOutcome(
                    CreatureActionSchema.InteractionAttack,
                    true,
                    true,
                    InteractionFailureReason.OutOfRange,
                    target.transform,
                    contact);

                Assert.That(outcome.Succeeded, Is.True);
                Assert.That(outcome.TargetKilled, Is.True);
                Assert.That(outcome.FailureReason, Is.EqualTo(InteractionFailureReason.None));
                Assert.That(outcome.Target, Is.SameAs(target.transform));
                Assert.That(outcome.ContactPoint, Is.EqualTo(contact));
            }
            finally
            {
                Object.DestroyImmediate(target);
            }
        }

        [Test]
        public void FailedOutcome_ReportsDiagnosticReason()
        {
            var outcome = new CreatureInteractionOutcome(
                CreatureActionSchema.InteractionDrink,
                false,
                false,
                InteractionFailureReason.Depleted);

            Assert.That(outcome.Succeeded, Is.False);
            Assert.That(outcome.FailureReason, Is.EqualTo(InteractionFailureReason.Depleted));
            Assert.That(outcome.TargetKilled, Is.False);
        }
    }
}

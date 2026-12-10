using EvoLife.Common;
using UnityEngine;

namespace EvoLife.AI
{
    public enum InteractionFailureReason : byte
    {
        None = 0,
        NoInteractor = 1,
        Cooldown = 2,
        InvalidActor = 3,
        WrongRole = 4,
        NoTarget = 5,
        OutOfRange = 6,
        Depleted = 7,
        Unavailable = 8
    }

    public readonly struct CreatureInteractionOutcome
    {
        public CreatureInteractionOutcome(
            int interaction,
            bool succeeded,
            bool targetKilled = false,
            InteractionFailureReason failureReason = InteractionFailureReason.None,
            Transform target = null,
            Vector3 contactPoint = default)
        {
            Interaction = interaction;
            Succeeded = succeeded;
            TargetKilled = targetKilled;
            FailureReason = succeeded ? InteractionFailureReason.None : failureReason;
            Target = target;
            ContactPoint = contactPoint;
        }

        public int Interaction { get; }
        public bool Succeeded { get; }
        public bool TargetKilled { get; }
        public InteractionFailureReason FailureReason { get; }
        public Transform Target { get; }
        public Vector3 ContactPoint { get; }

        public static CreatureInteractionOutcome None =>
            new CreatureInteractionOutcome(CreatureActionSchema.InteractionNone, false);
    }

    /// <summary>
    /// Optional outcome channel used by training rewards. Interaction ownership remains in
    /// Creatures / Environment; this only reports whether the requested action succeeded.
    /// </summary>
    public interface ICreatureInteractionOutcomeSource
    {
        CreatureInteractionOutcome LastOutcome { get; }
    }

    /// <summary>
    /// Local interaction adapter shared by PPO and the scripted baseline.
    /// Implementations must call Creatures / Environment owner APIs
    /// (<c>ConsumeFood</c>, <c>Drink</c>, <c>ApplyDamage</c>, <c>IResourceNode.TryConsume</c>)
    /// and must not write vital fields or teleport.
    /// </summary>
    public interface ICreatureInteractor
    {
        bool TryEat();

        bool TryDrink();

        bool TryAttack();

        void SetResting();

        /// <summary>
        /// Forwards <see cref="CreatureActionSchema.InteractionReproduceRequest"/> to
        /// Simulation via <see cref="IReproductionRequestHandler"/>. No-op when no
        /// handler is attached. Does not decide mating success.
        /// </summary>
        void RequestReproduce();
    }

    /// <summary>
    /// Canonical discrete-interaction dispatch used by the action executor.
    /// </summary>
    public static class CreatureActionExecution
    {
        public static bool TryApplyInteraction(ICreatureInteractor interactor, int interaction)
        {
            if (interactor == null)
            {
                return false;
            }

            switch (CreatureActionSchema.ClampInteraction(interaction))
            {
                case CreatureActionSchema.InteractionEat:
                    return interactor.TryEat();
                case CreatureActionSchema.InteractionDrink:
                    return interactor.TryDrink();
                case CreatureActionSchema.InteractionAttack:
                    return interactor.TryAttack();
                case CreatureActionSchema.InteractionRest:
                    interactor.SetResting();
                    return true;
                case CreatureActionSchema.InteractionReproduceRequest:
                    interactor.RequestReproduce();
                    return true;
                default:
                    return false;
            }
        }
    }
}

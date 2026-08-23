using EvoLife.Common;

namespace EvoLife.AI
{
    /// <summary>
    /// Process-local counters used by the command-line demo soak audit. They do not feed
    /// observations, rewards, policy decisions, or training configuration.
    /// </summary>
    public static class CreatureInteractionTelemetry
    {
        public static int HerbivoreEats { get; private set; }
        public static int PredatorFeeds { get; private set; }
        public static int HerbivoreDrinks { get; private set; }
        public static int PredatorDrinks { get; private set; }
        public static int PredatorAttacks { get; private set; }
        public static int PredatorKills { get; private set; }

        public static void Reset()
        {
            HerbivoreEats = 0;
            PredatorFeeds = 0;
            HerbivoreDrinks = 0;
            PredatorDrinks = 0;
            PredatorAttacks = 0;
            PredatorKills = 0;
        }

        public static void Record(CreatureRole role, int interaction, bool succeeded, bool killedTarget)
        {
            if (!succeeded) return;
            switch (interaction)
            {
                case CreatureActionSchema.InteractionEat:
                    if (role == CreatureRole.Predator) PredatorFeeds++;
                    else HerbivoreEats++;
                    break;
                case CreatureActionSchema.InteractionDrink:
                    if (role == CreatureRole.Predator) PredatorDrinks++;
                    else HerbivoreDrinks++;
                    break;
                case CreatureActionSchema.InteractionAttack:
                    if (role == CreatureRole.Predator)
                    {
                        PredatorAttacks++;
                        if (killedTarget) PredatorKills++;
                    }
                    break;
            }
        }
    }
}

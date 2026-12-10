namespace EvoLife.AI
{
    public static class CreatureObservationSchemaV3
    {
        public const int Version = 3;
        public const int SemanticRevision = 2;
        public const string SemanticHash = "v3r2-local-goal-group-20260824";
        public const int LegacyCount = CreatureObservationSchema.Size;
        public const int IntentCount = 12;
        public const int IndexIntent = LegacyCount;
        public const int IndexGoal = IndexIntent + IntentCount;
        public const int IndexLocomotion = IndexGoal + 3;
        public const int IndexWalkability = IndexLocomotion + 4;
        public const int IndexGroup = IndexWalkability + 2;
        public const int GroupCount = 12;
        public const int IndexEnvironment = IndexGroup + GroupCount;
        public const int Size = IndexEnvironment + 8;
    }
}

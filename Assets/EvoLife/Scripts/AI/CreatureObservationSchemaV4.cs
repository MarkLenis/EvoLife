namespace EvoLife.AI
{
    /// <summary>
    /// Tactical recurrent schema used by the full predator/prey retrain. The first
    /// 72 values are exactly semantic-v3r2; the appended block supplies opponent
    /// kinematics and pack/herd timing that cannot be reconstructed from one frame.
    /// </summary>
    public static class CreatureObservationSchemaV4
    {
        public const int Version = 4;
        public const int SemanticRevision = 1;
        public const string SemanticHash = "v4r1-opponent-kinematics-pack-timing-20260824";

        public const int LegacyCount = CreatureObservationSchemaV3.Size;
        public const int OpponentCount = 3;
        public const int ValuesPerOpponent = 5;
        public const int IndexOpponents = LegacyCount;
        public const int IndexClosingSpeed = IndexOpponents + OpponentCount * ValuesPerOpponent;
        public const int IndexTimeToContact = IndexClosingSpeed + 1;
        public const int IndexOpponentActivelyHunting = IndexTimeToContact + 1;
        public const int IndexFormationSlot = IndexOpponentActivelyHunting + 1;
        public const int FormationSlotCount = 4;
        public const int IndexHuntElapsed = IndexFormationSlot + FormationSlotCount;
        public const int IndexHuntCooldown = IndexHuntElapsed + 1;
        public const int Size = IndexHuntCooldown + 1;
    }

    public struct TacticalNeighborSample
    {
        public UnityEngine.Vector3 Direction;
        public UnityEngine.Vector3 RelativeVelocity;
        public float Distance;
        public bool ActivelyHunting;
    }
}

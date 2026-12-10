using UnityEngine;

namespace EvoLife.Common
{
    public enum AnimalIntentKind : byte
    {
        Forage = 0,
        Drink = 1,
        Rest = 2,
        Regroup = 3,
        Migrate = 4,
        Flee = 5,
        Patrol = 6,
        Stalk = 7,
        Chase = 8,
        Attack = 9,
        Feed = 10,
        Reproduce = 11
    }

    public enum LocomotionGait : byte
    {
        Idle = 0,
        Walk = 1,
        Run = 2
    }

    public enum SeasonKind : byte
    {
        Spring = 0,
        Summer = 1,
        Autumn = 2,
        Winter = 3
    }

    public enum ThreatResponseKind : byte
    {
        None = 0,
        Alert = 1,
        Flee = 2
    }

    public interface IReadOnlyAnimalIntent
    {
        AnimalIntentKind Intent { get; }
        Vector3 GoalPosition { get; }
        bool HasGoal { get; }
        float IntentAgeSeconds { get; }
    }

    public enum SleepPhase : byte
    {
        Awake = 0,
        SeekingBed = 1,
        LyingDown = 2,
        Sleeping = 3,
        Waking = 4
    }

    public enum SleepBoutKind : byte
    {
        None = 0,
        DaytimeDoze = 1,
        Circadian = 2,
        EnergyRecovery = 3,
        FailedHunt = 4,
        PostFeed = 5
    }

    /// <summary>Read-only presentation/diagnostic view of a planner-owned sleep bout.</summary>
    public interface IReadOnlySleepState
    {
        bool IsSleeping { get; }
        float SleepRemainingSeconds { get; }
        float SleepAnimationPlaybackRate { get; }
        SleepPhase SleepPhase { get; }
        SleepBoutKind SleepBoutKind { get; }
        Vector3 BedPosition { get; }
        string SleepInterruptionReason { get; }
    }

    public interface IReadOnlyThreatResponse
    {
        ThreatResponseKind ThreatResponse { get; }
        bool HasThreat { get; }
        Vector3 ThreatPosition { get; }
        float ThreatDistance { get; }
        bool ThreatIsActivelyHunting { get; }
    }

    /// <summary>Planner timing exposed to the tactical policy without transferring ownership.</summary>
    public interface IReadOnlyTacticalState
    {
        float HuntElapsedSeconds { get; }
        float HuntCooldownSeconds { get; }
        bool IsActivelyHunting { get; }
        bool IsPostFeedRetreating { get; }
        bool HasAttackSlot { get; }
    }

    public interface ILocomotionTelemetry
    {
        float DesiredSpeed { get; }
        float ActualSpeed { get; }
        float Acceleration { get; }
        float YawRateDegrees { get; }
        LocomotionGait Gait { get; }
        float StuckSeconds { get; }
        bool IsStuck { get; }
    }

    public interface ISocialGroupView
    {
        int GroupId { get; }
        bool IsGroupLeader { get; }
        int GroupMemberCount { get; }
        int NearbyMemberCount { get; }
        Vector3 GroupCenter { get; }
        Vector3 GroupHeading { get; }
        Vector3 LeaderPosition { get; }
        int FormationIndex { get; }
        Vector3 NearestMemberDirection { get; }
        float NearestMemberDistance { get; }
        Vector3 SeparationDirection { get; }
        float SeparationStrength { get; }
    }

    public interface IReadOnlySeasonState
    {
        SeasonKind Season { get; }
        float NormalizedYear { get; }
        float NormalizedSeason { get; }
        float TemperatureNormalized { get; }
        float ForageMultiplier { get; }
    }

    public interface INavigationTarget
    {
        Vector3 Position { get; }
        bool IsReachable { get; }
    }

    /// <summary>Optional presentation hook invoked for non-lethal population removal.</summary>
    public interface ICreatureRetirementCue
    {
        void PlayRetirementCue();
    }

    public interface IWaterAccessProvider
    {
        float WaterRadius { get; }
        bool ContainsWater(Vector3 position, float extraRadius = 0f);
        bool TryGetNearestAccessPoint(Vector3 fromPosition, out Vector3 accessPoint);
    }
}

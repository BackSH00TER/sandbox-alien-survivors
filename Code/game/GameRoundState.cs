using Sandbox;

/// <summary>Host-owned round state carried by a network-spawned child of the round manager.</summary>
public sealed class GameRoundState : Component
{
	[Sync(SyncFlags.FromHost)] public GameState State { get; set; } = GameState.InProgress;
	[Sync(SyncFlags.FromHost)] public TimeSince RoundClock { get; set; }
	[Sync(SyncFlags.FromHost)] public float RoundEndedAt { get; set; }
	[Sync(SyncFlags.FromHost)] public NetList<GameStatMoment> RoundMoments { get; private set; } = new();
	[Sync(SyncFlags.FromHost)] public NetList<GameScheduledEvent> ScheduledEvents { get; private set; } = new();

	/// <summary>When each random event slot rolls next, so a new host resumes the schedule instead of rerolling it.</summary>
	[Sync(SyncFlags.FromHost)] public NetList<float> SlotRollSeconds { get; private set; } = new();
	[Sync(SyncFlags.FromHost)] public GameEnemy Boss { get; set; }
	[Sync(SyncFlags.FromHost)] public bool BossSpawned { get; set; }
}

using Sandbox;

/// <summary>Host-owned round state carried by a network-spawned child of the round manager.</summary>
public sealed class GameRoundState : Component
{
	[Sync(SyncFlags.FromHost)] public GameMode Mode { get; set; } = GameMode.Survival;
	[Sync(SyncFlags.FromHost)] public System.Guid RoundId { get; set; }
	[Sync(SyncFlags.FromHost)] public bool BossDefeated { get; set; }
	[Sync(SyncFlags.FromHost)] public NetList<ulong> CompletionPlayers { get; private set; } = new();
	[Sync(SyncFlags.FromHost)] public ulong GlobalBossKillReporterSteamId { get; set; }
	[Sync(SyncFlags.FromHost)] public GameState State { get; set; } = GameState.InProgress;
	[Sync(SyncFlags.FromHost)] public TimeSince RoundClock { get; set; }
	[Sync(SyncFlags.FromHost)] public float RoundEndedAt { get; set; }
	[Sync(SyncFlags.FromHost)] public float DayNightDurationSeconds { get; set; }
	[Sync(SyncFlags.FromHost)] public Rotation DayNightSunRotation { get; set; }
	[Sync(SyncFlags.FromHost)] public Color DayNightSunColor { get; set; }
	[Sync(SyncFlags.FromHost)] public Color DayNightAmbientColor { get; set; }
	[Sync(SyncFlags.FromHost)] public Color DayNightSkyTint { get; set; }
	[Sync(SyncFlags.FromHost)] public float DayNightSunIntensity { get; set; }
	[Sync(SyncFlags.FromHost)] public bool DayNightBaselineReady { get; set; }
	[Sync(SyncFlags.FromHost)] public NetList<GameStatMoment> RoundMoments { get; private set; } = new();
	[Sync(SyncFlags.FromHost)] public NetList<GameScheduledEvent> ScheduledEvents { get; private set; } = new();

	/// <summary>When each random event slot rolls next, so a new host resumes the schedule instead of rerolling it.</summary>
	[Sync(SyncFlags.FromHost)] public NetList<float> SlotRollSeconds { get; private set; } = new();
	/// <summary>Independent weather roll deadlines, retained across host changes and late joins.</summary>
	[Sync(SyncFlags.FromHost)] public NetList<float> WeatherSlotRollSeconds { get; private set; } = new();
	[Sync(SyncFlags.FromHost)] public GameEnemy Boss { get; set; }
	[Sync(SyncFlags.FromHost)] public bool BossSpawned { get; set; }

	/// <summary>
	/// Players who left, by Steam ID. Not synced: when the host changes, the other clients rejoin with new players,
	/// and the new host gives them back the progress and stats it already had.
	/// </summary>
	public Dictionary<ulong, GamePlayerRecord> DepartedPlayers { get; } = new();
	public Dictionary<ulong, GameStatRecord> DepartedStats { get; } = new();
}

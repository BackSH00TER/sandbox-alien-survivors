using System;
using Sandbox;

/// <summary>Host-authored manual achievement evidence for this round, retained through host migration.</summary>
public sealed class GameAchievementState : Component
{
	[Sync(SyncFlags.FromHost)] public Guid RoundId { get; set; }
	[Sync(SyncFlags.FromHost)] public NetDictionary<ulong, GameAchievementLife> Lives { get; private set; } = new();
	[Sync(SyncFlags.FromHost)] public NetList<ulong> Rescuers { get; private set; } = new();
}

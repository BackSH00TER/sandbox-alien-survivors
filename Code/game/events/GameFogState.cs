using Sandbox;

/// <summary>Host-owned weather state carried by a network-spawned child of the round manager.</summary>
public sealed class GameFogState : Component
{
	[Sync(SyncFlags.FromHost)] public bool WeatherActive { get; set; }
	[Sync(SyncFlags.FromHost)] public TimeSince WeatherClock { get; set; }
}

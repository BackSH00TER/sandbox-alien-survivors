using System;
using System.IO;
using System.Linq;
using System.Text.Json;

internal static class RoundStateTests
{
	/// <summary>Guards the wiring only; it does not simulate the engine transport.</summary>
	internal static void Replication()
	{
		var scenePath = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "EnemyPrefabs",
			path3: "game.scene"
		);
		var sceneJson = File.ReadAllText(scenePath);
		using var scene = JsonDocument.Parse(sceneJson);
		var objects = scene.RootElement.GetProperty("GameObjects").EnumerateArray();
		var manager = objects.Single(HasGameManager);
		Check(manager.GetProperty("NetworkMode").GetInt32() == 2,
			"The round manager is expected to be snapshot-only; revisit GameRoundState if that changes.");

		var managerSource = ReadSource(fileName: "GameManager.cs");
		var stateSource = ReadSource(fileName: "GameRoundState.cs");
		Check(!managerSource.Contains("[Sync("), "Sync properties on the snapshot-only manager never reach clients.");
		foreach (var property in new[] { "State", "RoundClock", "RoundEndedAt", "RoundMoments", "ScheduledEvents", "SlotRollSeconds", "Boss", "BossSpawned" })
		{
			var isSynced = stateSource.Split('\n').Any(line => line.Contains("[Sync(SyncFlags.FromHost)]") && line.Contains($" {property} {{"));
			Check(isSynced, $"Round state must replicate {property} to clients.");
		}

		var clockStarted = managerSource.IndexOf("_round.RoundClock = 0f", StringComparison.Ordinal);
		var spawned = managerSource.IndexOf("roundObject.NetworkSpawn(spawnOptions)", StringComparison.Ordinal);
		Check(managerSource.Contains("roundObject.NetworkMode = NetworkMode.Object") && managerSource.Contains("AlwaysTransmit = true"),
			"Round state must be a network object that is sent regardless of visibility.");
		Check(clockStarted >= 0 && spawned > clockStarted, "The round clock must be set before clients receive the state.");
	}

	private static bool HasGameManager(JsonElement gameObject)
	{
		return gameObject.TryGetProperty("Components", out var components)
			&& components.EnumerateArray().Any(component => component.GetProperty("__type").GetString() == "GameManager");
	}

	private static string ReadSource(string fileName)
	{
		var path = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "RoundSources",
			path3: fileName
		);
		return File.ReadAllText(path);
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

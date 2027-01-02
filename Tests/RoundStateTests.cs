using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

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
		foreach (var property in new[] { "Mode", "RoundId", "BossDefeated", "CompletionPlayers", "GlobalBossKillReporterSteamId", "State", "RoundClock", "RoundEndedAt", "RoundMoments", "ScheduledEvents", "SlotRollSeconds", "WeatherSlotRollSeconds", "Boss", "BossSpawned" })
		{
			var isSynced = stateSource.Split('\n').Any(line => line.Contains("[Sync(SyncFlags.FromHost)]") && line.Contains($" {property} {{"));
			Check(isSynced, $"Round state must replicate {property} to clients.");
		}

		var clockStarted = managerSource.IndexOf("_round.RoundClock = 0f", StringComparison.Ordinal);
		var spawned = managerSource.IndexOf("roundObject.NetworkSpawn(spawnOptions)", StringComparison.Ordinal);
		Check(managerSource.Contains("roundObject.NetworkMode = NetworkMode.Object") && managerSource.Contains("AlwaysTransmit = true"),
			"Round state must be a network object that is sent regardless of visibility.");
		Check(clockStarted >= 0 && spawned > clockStarted, "The round clock must be set before clients receive the state.");

		var scheduleStart = managerSource.IndexOf("private void ScheduleEvents()", StringComparison.Ordinal);
		var scheduleEnd = managerSource.IndexOf("private void ResumeWeatherSchedule()", StringComparison.Ordinal);
		var scheduling = managerSource[scheduleStart..scheduleEnd];
		Check(scheduling.Contains("if (Mode != GameMode.Extraction)", StringComparison.Ordinal)
			&& !scheduling.Contains("return;", StringComparison.Ordinal)
			&& scheduling.Contains("ScheduleEvents(schedule: _weatherSchedule, rollSeconds: Round.WeatherSlotRollSeconds);", StringComparison.Ordinal),
			"Extraction must suppress random gameplay arrivals without suppressing independent weather.");
	}

	/// <summary>Fails when synced player state is added without deciding whether a rejoining player keeps it.</summary>
	internal static void PlayerRecord()
	{
		var notKept = new[] { "ModifierOfferId", "GodMode", "StunEndTime" };
		var renamed = new Dictionary<string, string> { ["EquippedWeapon"] = "Weapon" };
		var playerPath = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "ProjectileSources",
			path3: "GamePlayer.cs"
		);
		var playerSource = File.ReadAllText(playerPath);
		var recordSource = ReadSource(fileName: "GamePlayerRecord.cs");
		var synced = Regex.Matches(playerSource, @"\[Sync\(SyncFlags\.FromHost\)\]\s+(?:public|private)\s+[\w<>, ]+?\s+(\w+)\s*\{")
			.Select(match => match.Groups[1].Value)
			.ToList();
		Check(synced.Contains("Level") && synced.Contains("EffectModifierStacks"), "Synced player properties must be found in the source.");
		foreach (var property in synced.Except(notKept).Concat(new[] { "Health", "MaxHealth", "Armor" }))
		{
			var recordName = renamed.GetValueOrDefault(property, property);
			Check(recordSource.Contains($" {recordName} {{ get; init; }}"), $"Player record must hold {property}.");
			Check(playerSource.Contains($"{recordName} = {property}"), $"A departing player's {property} must be recorded.");
			Check(playerSource.Contains($"record.{recordName}"), $"A rejoining player's {property} must be restored.");
		}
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

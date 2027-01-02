using System;
using System.IO;
using System.Linq;
using System.Text.Json;

internal static class DayNightCycleTests
{
	internal static void Wrap()
	{
		Check(DayNightCycle.PhaseAt(0f, 600f) == 0f, "New rounds start at noon.");
		Check(DayNightCycle.PhaseAt(300f, 600f) == 0.5f, "Mid-cycle reaches midnight.");
		Check(DayNightCycle.PhaseAt(600f, 600f) == 0f, "Exact cycle boundary returns to noon.");
		Check(DayNightCycle.PhaseAt(1350f, 600f) == 0.25f, "Multiple wraps preserve time of day.");
		Check(DayNightCycle.PhaseAt(5f, 10f) == 0.5f, "Accelerated duration uses the same cycle.");
	}

	internal static void Transitions()
	{
		Check(DayNightCycle.NightAmountAt(0f) == 0f, "Noon retains authored lighting.");
		Check(DayNightCycle.NightAmountAt(0.5f) == 1f, "Midnight reaches full night.");
		Check(Math.Abs(DayNightCycle.NightAmountAt(0.25f) - 0.5f) < 0.00001f, "Dusk blends halfway.");
		Check(Math.Abs(DayNightCycle.TwilightAmountAt(0.25f) - 1f) < 0.00001f, "Dusk has a warm transition.");
		Check(DayNightCycle.TwilightAmountAt(0.5f) == 0f, "Midnight has no sunset tint.");
		for (var i = 0; i <= 1000; i++)
		{
			var phase = i / 1000f;
			var amount = DayNightCycle.NightAmountAt(phase);
			var reverse = DayNightCycle.NightAmountAt(1f - phase);
			Check(amount >= 0f && amount <= 1f, "Night blend remains bounded.");
			Check(Math.Abs(amount - reverse) < 0.00001f, "Dawn mirrors dusk.");
		}
		var beforeWrap = DayNightCycle.NightAmountAt(0.9999f);
		Check(beforeWrap == DayNightCycle.NightAmountAt(0f), "Lighting is continuous at wrap.");
		var transitionStart = DayNightCycle.NightAmountAt(0.15f);
		var justAfterStart = DayNightCycle.NightAmountAt(0.1501f);
		Check(justAfterStart - transitionStart < 0.000001f, "Transition starts with a smooth slope.");
	}

	internal static void Invalid()
	{
		ExpectInvalid(() => DayNightCycle.PhaseAt(float.NaN, 600f));
		ExpectInvalid(() => DayNightCycle.PhaseAt(-1f, 600f));
		ExpectInvalid(() => DayNightCycle.PhaseAt(0f, 0f));
		ExpectInvalid(() => DayNightCycle.PhaseAt(0f, float.PositiveInfinity));
		ExpectInvalid(() => DayNightCycle.NightAmountAt(-0.1f));
		ExpectInvalid(() => DayNightCycle.NightAmountAt(float.NaN));
	}

	internal static void LifecycleWiring()
	{
		var sourcePath = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "DayNightSources",
			path3: "GameDayNightCycle.cs"
		);
		var roundPath = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "RoundSources",
			path3: "GameRoundState.cs"
		);
		var managerPath = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "RoundSources",
			path3: "GameManager.cs"
		);
		var source = File.ReadAllText(sourcePath);
		var round = File.ReadAllText(roundPath);
		var manager = File.ReadAllText(managerPath);
		Check(round.Contains("[Sync(SyncFlags.FromHost)] public float DayNightDurationSeconds"),
			"The host's duration must reach late joins and survive host migration.");
		foreach (var property in new[] { "DayNightSunRotation", "DayNightSunColor", "DayNightAmbientColor", "DayNightSkyTint", "DayNightSunIntensity" })
		{
			Check(round.Split('\n').Any(line => line.Contains("[Sync(SyncFlags.FromHost)]") && line.Contains($" {property} {{")),
				$"The host's original noon {property} must be replicated, not recaptured from a tinted late-join snapshot.");
			Check(source.Contains($"round.{property}"), $"The rendered cycle must use shared {property}.");
		}
		Check(source.Contains("Networking.IsHost && !round.DayNightBaselineReady"),
			"Only the host initializes round-specific tuning, once per round.");
		Check(source.Contains("DayNightCycle.PhaseAt(manager.ElapsedSeconds, round.DayNightDurationSeconds)"),
			"Clients sample the replicated round clock, never their local component age.");
		Check(manager.Contains("Round.State == GameState.Ended ? Round.RoundEndedAt"),
			"End-of-round lighting must freeze at the shared end time.");
		Check(source.Contains("!manager.TimelineReady") && source.Contains("protected override void OnDisabled()")
			&& source.Contains("protected override void OnDestroy()"),
			"Pending replication and cleanup must restore the authored baseline.");
		Check(source.Contains("_fixtures.Update(scene: Scene, night: night)")
			&& source.Contains("_fixtures.Restore()") && source.Contains("_fixtures.Destroy()"),
			"Fixture illumination must share the cycle envelope and its reset/cleanup paths.");
		Check(!source.Contains("HeightColor") && !source.Contains("WeatherSlotRollSeconds"),
			"Cosmetic time must not interfere with fog opacity or weather scheduling.");
		var scenePath = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "EnemyPrefabs",
			path3: "game.scene"
		);
		var sceneJson = File.ReadAllText(scenePath);
		using var scene = JsonDocument.Parse(sceneJson);
		var components = scene.RootElement.GetProperty("GameObjects").EnumerateArray()
			.Where(gameObject => gameObject.TryGetProperty("Components", out _))
			.SelectMany(gameObject => gameObject.GetProperty("Components").EnumerateArray());
		var cycle = components.Single(component => component.GetProperty("__type").GetString() == "GameDayNightCycle");
		Check(cycle.GetProperty("Sun").GetProperty("component_type").GetString() == "DirectionalLight"
			&& cycle.GetProperty("Sky").GetProperty("component_type").GetString() == "SkyBox2D",
			"The active game scene must reference real native light and sky components.");
	}

	private static void ExpectInvalid(Action action)
	{
		try
		{
			action();
		}
		catch (ArgumentOutOfRangeException)
		{
			return;
		}
		throw new InvalidOperationException("Invalid cycle input must be rejected.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

using System;
using System.IO;
using System.Linq;
using System.Text.Json;

internal static class FogTests
{
	internal static void Envelope()
	{
		var samples = new (float Age, float Strength)[]
		{
			(-10f, 0f),
			(0f, 0f),
			(10f, 0.5f),
			(20f, 1f),
			(30f, 1f),
			(40f, 1f),
			(50f, 0.5f),
			(60f, 0f),
			(90f, 0f)
		};
		foreach (var sample in samples)
		{
			var strength = GameFogEnvelope.StrengthAt(elapsedSeconds: sample.Age);
			Check(strength == sample.Strength, $"Fog age {sample.Age} must produce strength {sample.Strength}.");
		}

		for (var age = 0f; age <= GameFogEnvelope.DurationSeconds; age += 0.5f)
		{
			var hostStrength = GameFogEnvelope.StrengthAt(elapsedSeconds: age);
			var lateJoinStrength = GameFogEnvelope.StrengthAt(elapsedSeconds: age);
			var mirroredAge = GameFogEnvelope.DurationSeconds - age;
			var mirroredStrength = GameFogEnvelope.StrengthAt(elapsedSeconds: mirroredAge);
			Check(hostStrength == lateJoinStrength && MathF.Abs(hostStrength - mirroredStrength) < 0.00001f,
				"Peers joining during either fade must use current event age, with symmetric fades.");
			Check(hostStrength >= 0f && hostStrength <= 1f, "Weather strength must stay normalized.");
		}

		foreach (var invalidAge in new[] { float.NaN, float.NegativeInfinity, float.PositiveInfinity })
		{
			var rejected = false;
			try
			{
				GameFogEnvelope.StrengthAt(elapsedSeconds: invalidAge);
			}
			catch (ArgumentOutOfRangeException)
			{
				rejected = true;
			}

			Check(rejected, "Nonfinite event ages must be rejected.");
		}
	}

	internal static void Overcast()
	{
		foreach (var age in new[] { -1f, 0f, 60f, 61f })
		{
			Check(GameOvercastClouds.ShadowStrengthAt(age) == 0f, "Outside its lifetime overcast must leave lighting unmodified.");
		}
		var fadeIn = GameOvercastClouds.ShadowStrengthAt(10f);
		var plateau = GameOvercastClouds.ShadowStrengthAt(30f);
		var lateJoinFadeOut = GameOvercastClouds.ShadowStrengthAt(50f);
		Check(fadeIn > 0f && fadeIn < plateau && fadeIn == lateJoinFadeOut && plateau <= 0.6f,
			"Replicated ages must produce gentle symmetric transitions, including joins during fade-out.");

		var pixels = GameOvercastClouds.CreatePixels();
		var shades = pixels.Where((_, index) => index % 4 == 0).Select(value => (int)value).ToArray();
		Check(shades.Max() - shades.Min() >= 150, "The projected cloud texture must have visible spatial contrast, not uniform dimming.");
		var size = GameOvercastClouds.TextureSize;
		for (var row = 0; row < size; row++)
		{
			for (var column = 0; column < size; column++)
			{
				var index = row * size + column;
				var next = row * size + (column + 1) % size;
				Check(Math.Abs(shades[index] - shades[next]) <= 20, "Cloud projection must stay smooth across the tiling seam and between texels.");
			}
		}
		Check(pixels.SequenceEqual(GameOvercastClouds.CreatePixels()), "Every peer must build identical cloud transmission from replicated state.");
	}

	internal static void Replication()
	{
		var scenePath = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "EnemyPrefabs",
			path3: "game.scene"
		);
		var sceneJson = File.ReadAllText(scenePath);
		using var scene = JsonDocument.Parse(sceneJson);
		var objects = scene.RootElement.GetProperty("GameObjects").EnumerateArray().ToArray();
		var manager = objects.Single(obj => HasComponent(obj, "GameManager"));
		Check(HasComponent(manager, "GameFog") && manager.GetProperty("NetworkMode").GetInt32() == 2,
			"The scene controller lives on a snapshot-only manager; its live state needs a separate network object.");

		var controller = ReadSource(fileName: "GameFog.cs");
		var state = ReadSource(fileName: "GameFogState.cs");
		Check(!controller.Contains("[Sync("), "Live sync properties must not remain on the snapshot-only controller.");
		Check(state.Contains("[Sync(SyncFlags.FromHost)] public bool WeatherActive")
			&& state.Contains("[Sync(SyncFlags.FromHost)] public TimeSince WeatherClock"),
			"Active state and event age must persist on the host-owned network component for late joins.");

		var start = MethodBody(
			source: controller,
			start: "public bool TryStart()",
			end: "protected override void OnUpdate()"
		);
		Check(start.Contains("!Networking.IsHost") && start.Contains("manager.State != GameState.InProgress"),
			"Only the host may start weather during a live round.");
		Check(start.Contains("weather.WeatherActive && weather.WeatherClock < DurationSeconds"),
			"An already-active weather event must reject overlap.");
		Check(start.Contains("parent: GameObject") && start.Contains("weatherObject.NetworkMode = NetworkMode.Object")
			&& start.Contains("weatherObject.AddComponent<GameFogState>()") && start.Contains("weather.GameObject.NetworkSpawn(spawnOptions)"),
			"The host must network-spawn an explicit state child rather than relying on scene snapshots.");
		Check(start.Contains("AlwaysTransmit = true"),
			"Global weather updates must reach every client regardless of visibility.");
		var clockInitialized = start.IndexOf("weather.WeatherClock = 0f", StringComparison.Ordinal);
		var activeInitialized = start.IndexOf("weather.WeatherActive = true", StringComparison.Ordinal);
		var spawned = start.IndexOf("weather.GameObject.NetworkSpawn(spawnOptions)", StringComparison.Ordinal);
		Check(clockInitialized >= 0 && activeInitialized > clockInitialized && spawned > activeInitialized,
			"The first network snapshot must contain both initialized clock and active state.");
		var reusedClockInitialized = start.IndexOf(
			value: "weather.WeatherClock = 0f",
			startIndex: spawned,
			comparisonType: StringComparison.Ordinal
		);
		var reusedActiveInitialized = start.IndexOf(
			value: "weather.WeatherActive = true",
			startIndex: spawned,
			comparisonType: StringComparison.Ordinal
		);
		Check(reusedClockInitialized > spawned && reusedActiveInitialized > reusedClockInitialized,
			"Reusing an existing network state must reset its clock and reactivate weather.");
		Check(start.Contains("weather.GameObject.Destroy();") && start.Contains("return false;"),
			"A failed state spawn must clean up and retain the scheduler retry path.");

		var update = MethodBody(
			source: controller,
			start: "protected override void OnUpdate()",
			end: "public static float StrengthAt"
		);
		Check(update.Contains("GetComponentInChildren<GameFogState>(includeDisabled: true)")
			&& update.Contains("weather.IsValid() && weather.WeatherActive")
			&& update.Contains("weatherActive ? weather.WeatherClock : 0f"),
			"Every peer must discover replicated state; absent state means ambient fog.");
		Check(!update.Contains("!Networking.IsHost") && !update.Contains("IsProxy"),
			"Non-host peers must not skip local fog presentation.");
		Check(update.Contains("Networking.IsHost && weatherActive && (!inRound || age >= DurationSeconds)")
			&& update.Contains("weather.WeatherActive = false;") && update.Contains("weatherActive = false;"),
			"Expiry and round end must stop replicated state and host presentation.");
		var stopped = update.IndexOf("weather.WeatherActive = false;", StringComparison.Ordinal);
		var validated = update.IndexOf("if (!ValidateConfiguration())", StringComparison.Ordinal);
		Check(stopped >= 0 && validated > stopped,
			"Invalid native fog configuration must not bypass host lifecycle cleanup.");
		Check(update.Contains("weatherActive && inRound ? StrengthAt(age) : 0f") && update.Contains("SetOpacity(opacity);"),
			"Each peer must render current event age and return to baseline when inactive.");

		var disabled = MethodBody(
			source: controller,
			start: "protected override void OnDisabled()",
			end: "protected override void OnDestroy()"
		);
		var destroyed = MethodBody(
			source: controller,
			start: "protected override void OnDestroy()",
			end: "private void Cleanup()"
		);
		Check(disabled.Contains("Cleanup();") && destroyed.Contains("Cleanup();"),
			"Both component disable and removal must clean up weather.");
		var cleanup = MethodBody(
			source: controller,
			start: "private void Cleanup()",
			end: "private void RestoreBaseline()"
		);
		Check(cleanup.Contains("RestoreBaseline();") && cleanup.Contains("if (Networking.IsHost)")
			&& cleanup.Contains("GetComponentInChildren<GameFogState>(includeDisabled: true)")
			&& cleanup.Contains("weather.WeatherActive = false;") && cleanup.Contains("weather.GameObject.Destroy();"),
			"All peers restore baseline; only the host destroys state, including disabled children.");
		Check(!controller.Contains("TargetFog.Destroy"), "Cleanup must preserve scene-authored native fog.");
	}

	private static bool HasComponent(JsonElement gameObject, string typeName)
	{
		return gameObject.TryGetProperty("Components", out var components)
			&& components.EnumerateArray().Any(component => component.GetProperty("__type").GetString() == typeName);
	}

	private static string ReadSource(string fileName)
	{
		var path = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "FogSources",
			path3: fileName
		);
		return File.ReadAllText(path);
	}

	private static string MethodBody(
		string source,
		string start,
		string end
	)
	{
		var startIndex = source.IndexOf(start, StringComparison.Ordinal);
		Check(startIndex >= 0, $"Missing source contract: {start}.");
		var endIndex = source.IndexOf(
			value: end,
			startIndex: startIndex + start.Length,
			comparisonType: StringComparison.Ordinal
		);
		Check(endIndex > startIndex, $"Missing source contract end: {end}.");
		return source[startIndex..endIndex];
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

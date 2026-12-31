using System;
using System.IO;

internal static class WeatherTests
{
	internal static void Envelope()
	{
		Check(GameWeatherEnvelope.StrengthAt(0f) == 0f && GameWeatherEnvelope.StrengthAt(90f) == 0f,
			"Weather must begin and end with no active precipitation or wind.");
		Check(MathF.Abs(GameWeatherEnvelope.StrengthAt(20f) - 1f) < 0.00001f
			&& MathF.Abs(GameWeatherEnvelope.StrengthAt(40f) - 0.2f) < 0.00001f,
			"The same event must reach a downpour and then a light sprinkle.");
		Check(GameWeatherEnvelope.WetnessAt(20f) == 0.5f && GameWeatherEnvelope.WetnessAt(40f) == 1f
			&& GameWeatherEnvelope.WetnessAt(75f) == 1f && GameWeatherEnvelope.WetnessAt(90f) == 0f,
			"Puddles must grow over time, persist through lighter rain and dry by expiry.");
		Check(MathF.Abs(GameWeatherEnvelope.WetnessAt(82.5f) - 0.5f) < 0.00001f,
			"The drying tail must not abruptly remove full-size puddles.");
		for (var age = -10f; age <= 100f; age += 0.1f)
		{
			var strength = GameWeatherEnvelope.StrengthAt(age);
			var wetness = GameWeatherEnvelope.WetnessAt(age);
			Check(strength >= 0f && strength <= 1f && wetness >= 0f && wetness <= 1f,
				"Weather presentation must remain normalized across the entire lifecycle.");
		}
		foreach (var invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
		{
			Reject(() => GameWeatherEnvelope.StrengthAt(invalid));
			Reject(() => GameWeatherEnvelope.WetnessAt(invalid));
		}
	}

	internal static void Replication()
	{
		var controller = ReadSource("GameWeather.cs");
		var state = ReadSource("GameWeatherState.cs");
		var actions = ReadSource("GameEventActions.cs");
		Check(controller.Contains("!Networking.IsHost") && controller.Contains("manager.State != GameState.InProgress")
			&& controller.Contains("state.WeatherActive && state.WeatherClock < GameWeatherEnvelope.DurationSeconds"),
			"Only a live-round host may start weather, and rain/wind must not overlap.");
		var initialized = controller.IndexOf("state.Kind = kind;", StringComparison.Ordinal);
		var spawned = controller.IndexOf("stateObject.NetworkSpawn(options)", StringComparison.Ordinal);
		Check(initialized >= 0 && spawned > initialized
			&& controller.Contains("state.WeatherClock = 0f;") && controller.Contains("AlwaysTransmit = true"),
			"The first transmitted snapshot must contain the selected kind and a reset event clock.");
		Check(state.Contains("[Sync(SyncFlags.FromHost)] public bool WeatherActive")
			&& state.Contains("[Sync(SyncFlags.FromHost)] public TimeSince WeatherClock")
			&& state.Contains("[Sync(SyncFlags.FromHost)] public GameEventKind Kind"),
			"Late joins need durable active state, age and kind, not a start-only broadcast.");
		Check(state.Contains("Networking.IsHost && WeatherActive && (!inRound || age >= GameWeatherEnvelope.DurationSeconds)")
			&& state.Contains("WeatherActive = false;") && state.Contains("if (!WeatherActive || !inRound)"),
			"Host expiry and round end must clear state; every peer must remove local presentation.");
		Check(state.Contains("GameWeatherEnvelope.StrengthAt(age)") && state.Contains("GameWeatherEnvelope.WetnessAt(age)")
			&& !state.Contains("IsProxy") && !state.Contains("Rpc."),
			"Each peer must render the replicated event age without restarting its fade.");
		Check(state.Contains("GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved")
			&& state.Contains("_visualRoot.Destroy();") && state.Contains("_sound?.Stop();") && state.Contains("_audio?.Close();"),
			"Local visuals and audio must be unsaved and released on stop/disable/removal.");
		Check(controller.Contains("protected override void OnDisabled()") && controller.Contains("protected override void OnDestroy()")
			&& controller.Contains("state.GameObject.Destroy();"),
			"Controller teardown must destroy the host network child so restart can recreate it.");
		Check(actions.Contains("[GameEventKind.Rain]") && actions.Contains("[GameEventKind.Wind]")
			&& actions.Contains("weather.TryStart(kind)"),
			"Both weather kinds must dispatch through the existing action registry.");
	}

	private static string ReadSource(string name)
	{
		var path = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "WeatherSources",
			path3: name
		);
		return File.ReadAllText(path);
	}

	private static void Reject(Action action)
	{
		try
		{
			action();
		}
		catch (ArgumentOutOfRangeException)
		{
			return;
		}
		throw new InvalidOperationException("Nonfinite weather ages must be rejected.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

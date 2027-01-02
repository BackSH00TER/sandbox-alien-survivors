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
		Check(GameWeatherEnvelope.SnowCoverageAt(0f) == 0f && GameWeatherEnvelope.SnowCoverageAt(30f) == 0.5f
			&& GameWeatherEnvelope.SnowCoverageAt(60f) == 1f && GameWeatherEnvelope.SnowCoverageAt(70f) == 1f,
			"Snow must accumulate gradually and persist independently of lighter snowfall.");
		Check(GameWeatherEnvelope.SnowCoverageAt(80f) == 0.5f && GameWeatherEnvelope.SnowCoverageAt(90f) == 0f,
			"Snow must melt smoothly and restore the map by event expiry.");
		for (var age = -10f; age <= 100f; age += 0.1f)
		{
			var strength = GameWeatherEnvelope.StrengthAt(age);
			var wetness = GameWeatherEnvelope.WetnessAt(age);
			var snow = GameWeatherEnvelope.SnowCoverageAt(age);
			Check(strength >= 0f && strength <= 1f && wetness >= 0f && wetness <= 1f && snow >= 0f && snow <= 1f,
				"Weather presentation must remain normalized across the entire lifecycle.");
		}
		foreach (var invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
		{
			Reject(() => GameWeatherEnvelope.StrengthAt(invalid));
			Reject(() => GameWeatherEnvelope.WetnessAt(invalid));
			Reject(() => GameWeatherEnvelope.SnowCoverageAt(invalid));
		}
	}

	internal static void Replication()
	{
		var controller = ReadSource("GameWeather.cs");
		var state = ReadSource("GameWeatherState.cs");
		var actions = ReadSource("GameEventActions.cs");
		Check(controller.Contains("!Networking.IsHost") && controller.Contains("manager.State != GameState.InProgress")
			&& controller.Contains("state.WeatherActive && state.WeatherClock < GameWeatherEnvelope.DurationSeconds")
			&& controller.Contains("GameEventActions.Create(GameObject)")
			&& controller.Contains("actions.Values.OfType<IGameWeatherAction>().Any(action => action.IsWeatherActive)"),
			"Only a live-round host may start weather, and weather kinds must not overlap.");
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
		Check(actions.Contains("[GameEventKind.Rain]") && actions.Contains("[GameEventKind.Wind]") && actions.Contains("[GameEventKind.Snow]")
			&& actions.Contains("weather.TryStart(kind)"),
			"All weather kinds must dispatch through the existing action registry.");
		Check(controller.Contains("GameEventKind.Snow") && state.Contains("GameWeatherEnvelope.SnowCoverageAt(age)"),
			"Snow must reuse host authority and derive accumulation from the replicated clock, including late joins.");
		Check(actions.Contains("interface IGameWeatherAction : IGameEventAction")
			&& actions.Contains("WeatherAction(GameWeather weather, GameEventKind kind) : IGameWeatherAction")
			&& actions.Contains("weather.IsValid() && weather.IsWeatherActiveFor(kind)")
			&& controller.Contains("IsWeatherActive && state.Kind == kind"),
			"Independent weather scheduling must observe the same host-owned live state as the visual controller.");
		var surface = ReadSource("GameWeatherSurface.cs");
		var wetShader = ReadSource("weather_wet.shader");
		Check(state.Contains("Kind == GameEventKind.Rain || Kind == GameEventKind.Snow")
			&& state.Contains("? GameWeatherEnvelope.WetnessAt(age)")
			&& state.Contains("_surface.UpdateCoverage(center: _groundCenter, amount: coverage);"),
			"Rain must coat the terrain using accumulated wetness, including late joins and gradual drying, without changing snow's coverage clock.");
		Check(surface.Contains("shaders/weather_wet.shader") && surface.Contains("overlay.MaterialOverride = _material;")
			&& !surface.Contains("renderer.MaterialOverride =") && !surface.Contains("renderer.Materials =")
			&& surface.Contains("renderer.GetComponentInParent<GameWeatherState>(includeDisabled: true).IsValid()")
			&& surface.Contains("overlay.GameObject.Destroy();") && surface.Contains("_exposure?.Dispose();"),
			"Wet sheen must use reversible local overlays, preserve the receiving materials and release exposure resources with the weather.");
		Check(wetShader.Contains("abs(i.Position.z - surfaceHeight)") && wetShader.Contains("normalize(i.Normal).z")
			&& wetShader.Contains("Blend(BlendMode.Additive), NoDepthWrite") && wetShader.Contains("ShaderFlag(\"overlay\")")
			&& wetShader.Contains("o.DiffuseScale = 0;") && wetShader.Contains("o.Additive = true;")
			&& wetShader.Contains("o.ScreenReflections = false;")
			&& surface.Contains("overlay.Attributes.Set(\"SurfacePuddles\"")
			&& !state.Contains("name: \"Rain Puddle\""),
			"Wet sheen must add reflected light without repainting the ground; pooled water must share exposed receiving geometry, not detached depth-writing planes or unsupported screen reflections.");
	}

	internal static void SnowExposure()
	{
		var exposure = new GameSnowExposure(Vector3.Zero);
		var a = new Vector3(
			x: -64f,
			y: -64f,
			z: 100f
		);
		var b = new Vector3(
			x: 64f,
			y: -64f,
			z: 200f
		);
		var c = new Vector3(
			x: -64f,
			y: 64f,
			z: 100f
		);
		exposure.AddTriangle(
			a: a,
			b: b,
			c: c
		);
		var sheltered = 31 * GameSnowExposure.Resolution + 31;
		Check(MathF.Abs(exposure.Heights[sheltered] - 137.5f) < 0.001f,
			"Exposure must follow a sloped rendered roof, not its flat physics bounds.");
		var floorA = Vector3.One.WithZ(0f) * -1024f;
		var floorB = floorA.WithX(1024f);
		var floorC = Vector3.One.WithZ(0f) * 1024f;
		var floorD = floorA.WithY(1024f);
		exposure.AddTriangle(
			a: floorA,
			b: floorB,
			c: floorC
		);
		exposure.AddTriangle(
			a: floorA,
			b: floorC,
			c: floorD
		);
		Check(MathF.Abs(exposure.Heights[sheltered] - 137.5f) < 0.001f
			&& exposure.Heights[40 * GameSnowExposure.Resolution + 40] == 0f,
			"Ground below a roof must retain the roof exposure height while open ground stays exposed, regardless of triangle order.");
		var before = exposure.Heights[sheltered];
		exposure.AddTriangle(
			a: a,
			b: a,
			c: a.WithZ(500f)
		);
		var far = Vector3.One * 10000f;
		exposure.AddTriangle(
			a: far,
			b: far + Vector3.Forward,
			c: far + Vector3.Left
		);
		Check(exposure.Heights[sheltered] == before && exposure.Heights[0] == 0f,
			"Vertical, degenerate and out-of-region geometry must not corrupt local exposure samples.");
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

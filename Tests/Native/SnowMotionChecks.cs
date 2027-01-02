if (!Game.IsPlaying || !Networking.IsHost)
{
	throw new InvalidOperationException("Run only in an owned isolated native host for Trello178.");
}

var scene = new Scene();
using var scope = scene.Push();
var phase = "setup";
try
{
	var source = FileSystem.Mounted.ReadAllText("scenes/game.scene");
	var sceneData = System.Text.Json.Nodes.JsonNode.Parse(source).AsObject();
	scene.Deserialize(sceneData);
	scene.Name = "Trello178 Snow Motion";
	var camera = scene.GetAllComponents<CameraComponent>().First();
	camera.Enabled = true;
	var managerObject = scene.CreateObject();
	managerObject.Name = "Snow Motion Manager";
	var manager = managerObject.AddComponent<GameManager>();
	var roundObject = new GameObject(
		parent: manager.GameObject,
		enabled: true,
		name: "Snow Motion Round"
	);
	var round = roundObject.AddComponent<GameRoundState>();
	round.State = GameState.InProgress;
	var weatherObject = new GameObject(
		parent: manager.GameObject,
		enabled: true,
		name: "Snow Motion State"
	);
	var state = weatherObject.AddComponent<GameWeatherState>();
	state.Kind = GameEventKind.Snow;
	state.WeatherActive = true;
	state.WeatherClock = 20f;
	var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var build = typeof(GameWeatherState).GetMethod("BuildVisuals", flags);
	var update = typeof(GameWeatherState).GetMethod("UpdateLines", flags);
	var tick = typeof(GameWeatherState).GetMethod("OnUpdate", flags);
	var cleanup = typeof(GameWeatherState).GetMethod("OnDisabled", flags);
	var flakeField = typeof(GameWeatherState).GetField("_snowflakes", flags);
	var motionField = typeof(GameWeatherState).GetField("_snowMotion", flags);
	var rootField = typeof(GameWeatherState).GetField("_visualRoot", flags);
	phase = "building snow";
	build.Invoke(state, null);
	var flakes = (List<LineRenderer>)flakeField.GetValue(state);
	update.Invoke(state, new object[] { 20f, 1f });
	var initial = flakes.Select(line => line.VectorPoints[0]).ToArray();
	var cameraStart = camera.WorldPosition;
	var landmarks = scene.GetAllComponents<ModelRenderer>().ToArray();
	var landmarkPositions = landmarks.Select(renderer => renderer.WorldPosition).ToArray();
	var maximumShift = 0f;
	phase = "moving camera";
	foreach (var displacement in new[] { Vector3.Forward * 120f, Vector3.Left * -900f, Vector3.One * 10000f })
	{
		camera.WorldPosition = cameraStart + displacement;
		update.Invoke(state, new object[] { 20f, 1f });
		for (var index = 0; index < flakes.Count; index++)
		{
			var shift = (flakes[index].VectorPoints[0] - initial[index]).Length;
			maximumShift = MathF.Max(maximumShift, shift);
			Check(shift < 0.01f, "Moving or teleporting the camera translated an existing native snowflake.");
			var length = (flakes[index].VectorPoints[2] - flakes[index].VectorPoints[0]).Length;
			Check(MathF.Abs(length - 2.4f) < 0.01f, "Camera motion stretched a snowflake.");
		}
	}
	Check(landmarks.Select((renderer, index) => renderer.WorldPosition == landmarkPositions[index]).All(value => value),
		"The world landmarks must remain stationary throughout the moving-camera check.");
	camera.WorldPosition = cameraStart;
	update.Invoke(state, new object[] { 20.01f, 1f });
	Check(MathF.Abs(flakes[0].VectorPoints[0].z - initial[0].z + 0.65f) < 0.01f,
		"Existing native snow must continue falling downward at 65 world units per second.");
	Check(flakes.Count == 192 && ((List<GameSnowMotion>)motionField.GetValue(state)).Count == 192,
		"Native snowfall must retain its bounded population.");
	update.Invoke(state, new object[] { 20.02f, 0.2f });
	Check(flakes.Count(line => line.Enabled) == 39, "Lighter snowfall must preserve the existing density envelope.");
	phase = "disable cleanup";
	cleanup.Invoke(state, null);
	Check(flakes.Count == 0 && ((List<GameSnowMotion>)motionField.GetValue(state)).Count == 0,
		"Disable cleanup must release native flakes and their birth state.");

	phase = "moving rain camera";
	state.Kind = GameEventKind.Rain;
	build.Invoke(state, null);
	var rain = (List<LineRenderer>)typeof(GameWeatherState).GetField("_rain", flags).GetValue(state);
	update.Invoke(state, new object[] { 20f, 1f });
	var rainInitial = rain.Select(line => line.VectorPoints[0]).ToArray();
	var rainTail = rain[0].VectorPoints[2] - rainInitial[0];
	var maximumRainShift = 0f;
	foreach (var displacement in new[] { Vector3.Forward * 120f, Vector3.Left * -900f, Vector3.One * 10000f })
	{
		camera.WorldPosition = cameraStart + displacement;
		update.Invoke(state, new object[] { 20f, 1f });
		for (var index = 0; index < rain.Count; index++)
		{
			var shift = (rain[index].VectorPoints[0] - rainInitial[index]).Length;
			maximumRainShift = MathF.Max(maximumRainShift, shift);
			Check(shift < 0.01f, "Moving or teleporting the camera translated an existing native raindrop.");
			var tail = rain[index].VectorPoints[2] - rain[index].VectorPoints[0];
			Check((tail - rainTail).Length < 0.01f, "Camera movement stretched a rain streak.");
		}
	}
	camera.WorldPosition = cameraStart;
	update.Invoke(state, new object[] { 20.001f, 1f });
	Check(MathF.Abs(rain[0].VectorPoints[0].z - rainInitial[0].z + 0.72f) < 0.01f,
		"Native rain must retain its 720 world-unit-per-second fall speed.");
	Check(rain.Count == 256, "Rain must retain its bounded native population.");
	update.Invoke(state, new object[] { 20.002f, 0.2f });
	Check(rain.Count(line => line.Enabled) == 52, "Light rain must preserve the density envelope.");
	Check(landmarks.Select((renderer, index) => renderer.WorldPosition == landmarkPositions[index]).All(value => value),
		"Rain camera motion must not move the world landmarks.");
	cleanup.Invoke(state, null);
	var rainMotion = (List<GameRainMotion>)typeof(GameWeatherState).GetField("_rainMotion", flags).GetValue(state);
	Check(rain.Count == 0 && rainMotion.Count == 0, "Rain cleanup must release drops and their birth state.");

	foreach (var kind in new[] { GameEventKind.Rain, GameEventKind.Wind, GameEventKind.Snow })
	{
		phase = $"{kind} expiry";
		state.Kind = kind;
		state.WeatherActive = true;
		state.WeatherClock = 20f;
		build.Invoke(state, null);
		Check(((GameObject)rootField.GetValue(state)).IsValid(), "Each weather kind must recreate local presentation.");
		state.WeatherClock = 90f;
		tick.Invoke(state, null);
		await Task.Delay(millisecondsDelay: 100, cancellationToken: cancellationToken);
		Check(!state.WeatherActive && !((GameObject)rootField.GetValue(state)).IsValid(),
			"Natural expiry must clear every weather kind and its local presentation.");
	}
	state.Kind = GameEventKind.Snow;
	state.WeatherActive = true;
	state.WeatherClock = 20f;
	build.Invoke(state, null);
	round.State = GameState.Ended;
	tick.Invoke(state, null);
	await Task.Delay(millisecondsDelay: 100, cancellationToken: cancellationToken);
	Check(!state.WeatherActive && !((GameObject)rootField.GetValue(state)).IsValid(),
		"Round end must clear snowfall and its local presentation.");
	return new
	{
		MaximumWorldShift = maximumShift,
		MaximumRainWorldShift = maximumRainShift,
		Landmarks = landmarks.Length,
		Passed = "snow/rain moving camera, teleport, stationary landmarks, downward fall, no stretching, density, disable/restart, rain/wind/snow expiry, round end",
		Scope = "Native production components in a disposable deserialized game scene; deterministic method ticks, not multiplayer transport or player-input automation."
	};
}
catch (System.Reflection.TargetInvocationException exception) when (exception.InnerException is not null)
{
	throw new InvalidOperationException($"{phase}: {exception.InnerException}", exception.InnerException);
}
finally
{
	scene.Destroy();
}

void Check(bool condition, string message)
{
	if (!condition)
	{
		throw new InvalidOperationException(message);
	}
}

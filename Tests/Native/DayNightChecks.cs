var scene = Game.ActiveScene;
var manager = scene.GetAllComponents<GameManager>().Single();
var cycle = scene.GetAllComponents<GameDayNightCycle>().Single();
if (!Networking.IsHost || !manager.TimelineReady)
{
	throw new InvalidOperationException("Run in the host's playing game scene after round initialization.");
}

var round = manager.Round;
var originalState = round.State;
var originalEnd = round.RoundEndedAt;
var originalDuration = round.DayNightDurationSeconds;
var originalTuning = cycle.DurationSeconds;
var shouldEndWhenAllDead = manager.ShouldEndWhenAllDead;
GameDayNightCycle snapshotCycle = null;
manager.ShouldEndWhenAllDead = false;

try
{
	round.State = GameState.Ended;
	round.RoundEndedAt = 0f;
	round.DayNightDurationSeconds = 10f;
	await Task.Delay(250, cancellationToken);
	var dayIntensity = cycle.Sun.Intensity;
	var dayRotation = cycle.Sun.WorldRotation;
	var dayAmbient = cycle.Sun.SkyColor;
	var daySky = cycle.Sky.Tint;
	if (dayIntensity <= 0f)
	{
		throw new InvalidOperationException("The authored sun must emit light.");
	}

	round.RoundEndedAt = 5f;
	await Task.Delay(250, cancellationToken);
	if (Math.Abs(cycle.Sun.Intensity - dayIntensity * 0.02f) > 0.001f
		|| cycle.Sky.Tint.r >= daySky.r
		|| cycle.Sun.WorldRotation == dayRotation)
	{
		throw new InvalidOperationException("Midnight must change rendered light, sky and sun direction.");
	}
	if (cycle.Sun.SkyColor.r < dayAmbient.r * 0.64f
		|| cycle.Sun.SkyColor.b < dayAmbient.b * 0.99f)
	{
		throw new InvalidOperationException("Night must retain the ambient visibility floor.");
	}
	var moon = scene.GetAllComponents<DirectionalLight>()
		.Single(light => light.GameObject.Name == "Night visibility light");
	if (moon.Intensity < dayIntensity * 0.2f)
	{
		throw new InvalidOperationException("Night must provide native moon illumination for combat readability.");
	}
	var nightRotation = cycle.Sun.WorldRotation;
	await Task.Delay(250, cancellationToken);
	if (cycle.Sun.WorldRotation != nightRotation)
	{
		throw new InvalidOperationException("Ended rounds must freeze lighting despite local time advancing.");
	}

	cycle.DurationSeconds = 20f;
	await Task.Delay(250, cancellationToken);
	if (round.DayNightDurationSeconds != 10f || cycle.Sun.WorldRotation != nightRotation)
	{
		throw new InvalidOperationException("Running rounds must use the host's snapshotted duration.");
	}

	cycle.Enabled = false;
	await Task.Delay(250, cancellationToken);
	if (cycle.Sun.Intensity != dayIntensity || cycle.Sun.WorldRotation != dayRotation || cycle.Sky.Tint != daySky)
	{
		throw new InvalidOperationException("Disabling the cycle must restore authored noon.");
	}
	if (scene.GetAllComponents<DirectionalLight>().Any(light => light.GameObject.Name == "Night visibility light"))
	{
		throw new InvalidOperationException("Disabling must remove the owned moon light.");
	}
	cycle.Enabled = true;
	await Task.Delay(250, cancellationToken);
	if (cycle.Sun.WorldRotation != nightRotation)
	{
		throw new InvalidOperationException("Re-enabling must resume current shared time, not restart locally.");
	}

	round.RoundEndedAt = 10f;
	await Task.Delay(250, cancellationToken);
	if (cycle.Sun.Intensity != dayIntensity || cycle.Sun.WorldRotation != dayRotation || cycle.Sky.Tint != daySky)
	{
		throw new InvalidOperationException("Wrapping must restore exactly the authored noon baseline.");
	}

	cycle.Enabled = false;
	cycle.Sun.Intensity = dayIntensity * 0.02f;
	cycle.Sky.Tint = daySky * 0.1f;
	snapshotCycle = manager.GameObject.AddComponent<GameDayNightCycle>();
	snapshotCycle.Sun = cycle.Sun;
	snapshotCycle.Sky = cycle.Sky;
	await Task.Delay(250, cancellationToken);
	if (snapshotCycle.Sun.Intensity != dayIntensity || snapshotCycle.Sky.Tint != daySky)
	{
		throw new InvalidOperationException("A recreated component must use replicated noon, not its already tinted scene snapshot.");
	}

	return new
	{
		Passed = 9,
		Checks = "native noon/night, ambient floor, moon illumination/cleanup, end freeze, shared duration, disable, resume, wrap, tinted snapshot baseline",
		Players = scene.GetAllComponents<GamePlayer>().Count(),
		DayIntensity = dayIntensity,
		NightIntensity = dayIntensity * 0.02f,
		DayAmbient = dayAmbient.ToString(),
		DaySky = daySky.ToString()
	};
}
finally
{
	if (snapshotCycle.IsValid())
	{
		snapshotCycle.Destroy();
	}
	cycle.Enabled = true;
	cycle.DurationSeconds = originalTuning;
	round.DayNightDurationSeconds = originalDuration;
	round.RoundEndedAt = originalEnd;
	round.State = originalState;
	manager.ShouldEndWhenAllDead = shouldEndWhenAllDead;
}

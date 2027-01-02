var scene = Game.ActiveScene;
var manager = scene.GetAllComponents<GameManager>().Single();
var cycle = scene.GetAllComponents<GameDayNightCycle>().Single();
for (var attempt = 0; attempt < 100 && !manager.TimelineReady; attempt++)
{
	await Task.Delay(100, cancellationToken);
}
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
var extraFixtures = new List<GameObject>();
manager.ShouldEndWhenAllDead = false;

PointLight[] FixtureLights()
{
	return scene.GetAllObjects(true)
		.SelectMany(gameObject => gameObject.Components.GetAll<PointLight>(FindMode.InSelf | FindMode.Enabled | FindMode.Disabled))
		.Where(light => light.GameObject.Name == "Night fixture light").ToArray();
}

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
	var fixtureLights = FixtureLights();
	if (fixtureLights.Length != 36 || fixtureLights.Any(light => light.Enabled || light.Intensity != 0f))
	{
		throw new InvalidOperationException("Noon must keep all 20 lamps and 16 porches off.");
	}
	if (dayIntensity <= 0f)
	{
		throw new InvalidOperationException("The authored sun must emit light.");
	}

	round.RoundEndedAt = 5f;
	await Task.Delay(250, cancellationToken);
	if (fixtureLights.Any(light => !light.Enabled || light.Intensity != 4f || light.Shadows
		|| light.Radius > 340f || light.WorldPosition.z >= light.Radius
		|| (light.WorldScale - Vector3.One).Length > 0.001f
		|| light.GameObject.NetworkMode != NetworkMode.Never))
	{
		throw new InvalidOperationException("Midnight requires bounded, local, shadowless native fixture illumination.");
	}
	if (fixtureLights.Count(light => light.GameObject.Parent.Name.StartsWith("Street Lamp")) != 20)
	{
		throw new InvalidOperationException("The streetlamp lights must be attached to the authored lamp models.");
	}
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
	round.RoundEndedAt = 2.5f;
	await Task.Delay(250, cancellationToken);
	if (fixtureLights.Any(light => Math.Abs(light.Intensity - 2f) > 0.0001f))
	{
		throw new InvalidOperationException("Dusk fixture illumination must smoothly follow the shared phase.");
	}
	round.RoundEndedAt = 5f;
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
	if (FixtureLights().Length != 0)
	{
		throw new InvalidOperationException("Disabling the cycle must destroy its fixture lights.");
	}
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
	fixtureLights = FixtureLights();
	if (fixtureLights.Length != 36 || fixtureLights.Any(light => light.Intensity != 4f))
	{
		throw new InvalidOperationException("Re-enabling must rebuild fixtures at midnight without duplicates.");
	}

	round.RoundEndedAt = 10f;
	await Task.Delay(250, cancellationToken);
	if (cycle.Sun.Intensity != dayIntensity || cycle.Sun.WorldRotation != dayRotation || cycle.Sky.Tint != daySky)
	{
		throw new InvalidOperationException("Wrapping must restore exactly the authored noon baseline.");
	}
	if (fixtureLights.Any(light => light.Enabled || light.Intensity != 0f))
	{
		throw new InvalidOperationException("Cycle wrap must switch fixture lights off exactly.");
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
	round.RoundEndedAt = 5f;
	await Task.Delay(250, cancellationToken);
	fixtureLights = FixtureLights();
	if (fixtureLights.Length != 36 || fixtureLights.Any(light => light.Intensity != 4f))
	{
		throw new InvalidOperationException("A recreated cycle must immediately use the shared midnight fixture state.");
	}
	snapshotCycle.Destroy();
	snapshotCycle = null;
	await Task.Delay(250, cancellationToken);
	for (var i = 0; i < 8; i++)
	{
		var extra = new GameObject(
			parent: manager.GameObject,
			enabled: true,
			name: "Budget test lamp"
		);
		extra.NetworkMode = NetworkMode.Never;
		extraFixtures.Add(extra);
		var renderer = extra.AddComponent<ModelRenderer>();
		renderer.Model = Model.Load("models/suburbs/mod_suburbs_streetlamp.vmdl");
	}
	cycle.Enabled = true;
	await Task.Delay(250, cancellationToken);
	var budgetCount = FixtureLights().Length;
	if (budgetCount != 40)
	{
		throw new InvalidOperationException($"44 candidate fixtures must stop at 40 native lights, not {budgetCount}.");
	}

	return new
	{
		Passed = 18,
		Checks = "native noon/night, fixture count/placement/bounds/locality, dusk blend, fixture cleanup/resume/wrap, recreated midnight, 40-light cap, ambient floor, moon illumination/cleanup, end freeze, shared duration, tinted snapshot baseline",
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
	cycle.Enabled = false;
	foreach (var extra in extraFixtures)
	{
		if (extra.IsValid())
		{
			extra.Destroy();
		}
	}
	cycle.Enabled = true;
	cycle.DurationSeconds = originalTuning;
	round.DayNightDurationSeconds = originalDuration;
	round.RoundEndedAt = originalEnd;
	round.State = originalState;
	manager.ShouldEndWhenAllDead = shouldEndWhenAllDead;
}

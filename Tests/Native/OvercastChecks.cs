if (!Game.IsPlaying || !Networking.IsHost || Game.ActiveScene?.Name != "Trello172 Overcast")
{
	throw new InvalidOperationException("Run only in the isolated overcast host's game scene, renamed at runtime to Trello172 Overcast.");
}

var scene = Game.ActiveScene;
var manager = scene.GetAllComponents<GameManager>().Single();
manager.ShouldEndWhenAllDead = false;
var overcast = manager.GetOrAddComponent<GameOvercast>();
var cycle = manager.GetComponent<GameDayNightCycle>();
if (cycle.IsValid())
{
	cycle.Enabled = false;
}
var sun = cycle.IsValid() ? cycle.Sun : scene.GetAllComponents<DirectionalLight>().Single();
var originalColor = sun.LightColor;
var originalIntensity = sun.Intensity;
var originalRotation = sun.WorldRotation;
var passed = new List<string>();

void Check(bool condition, string message)
{
	if (!condition)
	{
		throw new InvalidOperationException(message);
	}
}

async Task Settle()
{
	await Task.Delay(millisecondsDelay: 250, cancellationToken: cancellationToken);
}

foreach (var spawner in scene.GetAllComponents<GameEnemySpawner>())
{
	spawner.Enabled = false;
}
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
foreach (var fieldName in new[] { "_eventSchedule", "_weatherSchedule" })
{
	var category = fieldName == "_weatherSchedule" ? GameEventCategory.Weather : GameEventCategory.Gameplay;
	var schedule = new GameEventSchedule(
		slots: Array.Empty<GameEventSlot>(),
		fixedEvents: Array.Empty<GameFixedEvent>(),
		category: category
	);
	typeof(GameManager).GetField(fieldName, flags).SetValue(manager, schedule);
}
manager.Round.ScheduledEvents.Clear();
Check(manager.TryStartEvent(GameEventKind.Overcast), "The production dispatcher must start overcast.");
var state = manager.GetComponentInChildren<GameOvercastState>(includeDisabled: true);
Check(state.IsValid() && state.WeatherActive && overcast.IsWeatherActive, "Successful start requires persistent active state.");
state.WeatherClock = 30f;
await Settle();
var shadows = state.GetComponentInChildren<LightModulator>();
Check(shadows.IsValid() && shadows.Active && shadows.Texture != null && shadows.Strength > 0f,
	"Actual native light modulation must exist, not just a cloudy label or global dimming.");
Check(shadows.Effect == LightModulator.ModulationEffect.CloudShadows
	&& shadows.CloudShadowSpeed == 0f && shadows.CloudShadowTimeOffset >= 12f,
	"Moving cloud shader phase must use the replicated age rather than a peer's camera clock.");
Check(!overcast.TryStart() && !manager.TryStartEvent(GameEventKind.ThickFog),
	"Direct and scheduled starts must reject overlapping weather.");
var ambientWeather = manager.GetComponent<GameWeather>();
Check(!ambientWeather.TryStart(GameEventKind.Rain) && !manager.TryStartEvent(GameEventKind.Rain),
	"Direct rain starts and the production dispatcher must also reject active overcast.");
Check(sun.LightColor == originalColor && sun.Intensity == originalIntensity && sun.WorldRotation == originalRotation,
	"Weather must never overwrite native baseline lighting.");
passed.Add("production dispatch creates real native shadow state; age controls phase and strength; fog overlap rejected");

state.WeatherClock = 50f;
await Settle();
Check(shadows.Strength > 0f && shadows.Strength < 0.3f, "A late-join fade-out age must resume the current envelope.");
sun.Intensity = originalIntensity * 0.8f;
state.WeatherClock = 60f;
await Settle();
Check(!state.WeatherActive && !overcast.IsWeatherActive && !shadows.IsValid(),
	"Expiry must remove the cloud projection and release weather capacity.");
Check(sun.Intensity == originalIntensity * 0.8f, "Restoration must reveal the current baseline, not restore cached day values.");
passed.Add("fade-out and expiry remove shadows without restoring stale baseline");

Check(overcast.TryStart(), "Weather must be restartable after expiry.");
state.WeatherClock = 30f;
await Settle();
shadows = state.GetComponentInChildren<LightModulator>();
state.Enabled = false;
await Settle();
Check(!state.WeatherActive && !shadows.IsValid(), "State disable must clear active weather and local shadows.");
Check(!overcast.TryStart(), "A disabled state must fail explicitly rather than report weather started without rendering.");
state.Enabled = true;
Check(overcast.TryStart(), "Re-enabling state must allow another weather occurrence.");
state.WeatherClock = 30f;
await Settle();
overcast.Enabled = false;
await Settle();
Check(!state.IsValid() && !scene.GetAllComponents<LightModulator>().Any(),
	"Controller disable must destroy its network state and local cloud projection.");
overcast.Enabled = true;
Check(overcast.TryStart(), "Controller re-enable must recreate network state.");
state = manager.GetComponentInChildren<GameOvercastState>(includeDisabled: true);
state.WeatherClock = 30f;
await Settle();
manager.Round.State = GameState.Ended;
await Settle();
Check(!state.WeatherActive && !scene.GetAllComponents<LightModulator>().Any(),
	"Round end must clear weather and restore unmodified lighting.");
passed.Add("state disable, controller disable/re-enable and round end restore lighting and release capacity");

sun.Intensity = originalIntensity;
return new
{
	Passed = passed,
	Scope = "Actual isolated local host lifecycle and native shadow state. Not rendered screenshot or multiplayer transport proof."
};

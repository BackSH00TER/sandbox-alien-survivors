if (!Game.IsPlaying || !Networking.IsHost || Game.ActiveScene?.Name != "Trello168 Weather Separation")
{
	throw new InvalidOperationException("Run only in an isolated host playing the game scene, renamed at runtime to Trello168 Weather Separation.");
}

var scene = Game.ActiveScene;
var manager = scene.GetAllComponents<GameManager>().Single();
var fog = manager.GetComponent<GameFog>();
var round = manager.Round;
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var gameplayField = typeof(GameManager).GetField("_eventSchedule", flags);
var weatherField = typeof(GameManager).GetField("_weatherSchedule", flags);
var passed = new List<string>();
manager.ShouldEndWhenAllDead = false;
foreach (var player in scene.GetAllComponents<GamePlayer>())
{
	if (!player.GodMode)
	{
		player.DebugToggleGodMode();
	}
}
foreach (var spawner in scene.GetAllComponents<GameEnemySpawner>())
{
	spawner.Enabled = false;
}

void Check(bool condition, string message)
{
	if (!condition)
	{
		throw new InvalidOperationException(message);
	}
}

GameEventSchedule EmptySchedule(GameEventCategory category)
{
	return new GameEventSchedule(
		slots: Array.Empty<GameEventSlot>(),
		fixedEvents: Array.Empty<GameFixedEvent>(),
		category: category
	);
}

async Task Settle()
{
	await Task.Delay(millisecondsDelay: 250, cancellationToken: cancellationToken);
}

Check(round.IsValid() && manager.State == GameState.InProgress && fog.IsValid(),
	"The fixture requires a fresh, live game round with the real fog controller.");
var emptyGameplay = EmptySchedule(GameEventCategory.Gameplay);
var emptyWeather = EmptySchedule(GameEventCategory.Weather);
gameplayField.SetValue(manager, emptyGameplay);
weatherField.SetValue(manager, emptyWeather);
round.ScheduledEvents.Clear();
Check(manager.TryStartEvent(GameEventKind.ThickFog), "The host must start real fog through the production dispatcher.");
var weather = manager.GetComponentInChildren<GameFogState>(includeDisabled: true);
Check(weather.IsValid() && weather.WeatherActive && fog.IsWeatherActive, "Fog must create persistent active network state.");
weather.WeatherClock = 20f;
Check(!manager.TryStartEvent(GameEventKind.ThickFog) && !fog.TryStart(), "Both dispatched and direct weather starts must reject stacking.");

var due = manager.ElapsedSeconds;
round.ScheduledEvents.Add(new GameScheduledEvent(Kind: GameEventKind.ThickFog, Seconds: due));
var gameplay = new GameEventSchedule(
	slots: new[]
	{
		new GameEventSlot
		{
			FirstRollSeconds = due,
			Rarities = new[] { new RarityBucket(id: GameRarity.Uncommon, chance: 1f) }
		}
	},
	fixedEvents: Array.Empty<GameFixedEvent>()
);
gameplayField.SetValue(manager, gameplay);
await Settle();
var arrival = round.ScheduledEvents.Single(item => item.Kind == GameEventKind.WeaponAirdrop);
Check(arrival.Occurred && arrival.Seconds >= due && arrival.Seconds - due < 1f,
	"An actual scheduled airdrop must start on its due update while fog is active, without weather delaying it.");
Check(scene.GetAllComponents<GameWeaponAirdrop>().Any() && weather.WeatherActive && fog.IsWeatherActive
	&& weather.WeatherClock >= 20f && weather.WeatherClock < 25f,
	"Starting gameplay must spawn the real delivery without resetting or clearing weather.");
var pendingWeather = round.ScheduledEvents[0];
Check(!pendingWeather.Occurred, "Busy weather must remain pending without suppressing the gameplay event in the same update.");
round.ScheduledEvents[0] = pendingWeather with { Occurred = true };
passed.Add("real scheduled airdrop starts on time despite busy weather retry; single weather capacity and original fog clock retained");

await Task.Delay(millisecondsDelay: 7000, cancellationToken: cancellationToken);
Check(!scene.GetAllComponents<GameWeaponAirdrop>().Any() && weather.WeatherActive && fog.IsWeatherActive,
	"Natural gameplay delivery expiry must not erase active fog.");
passed.Add("natural gameplay delivery expiry leaves active weather intact");

Check(manager.TryStartEvent(GameEventKind.WeaponAirdrop), "Gameplay must also start through the manual/dev dispatcher during fog.");
await Settle();
var activeDelivery = scene.GetAllComponents<GameWeaponAirdrop>().Single();
weather.WeatherClock = GameFog.DurationSeconds;
await Settle();
Check(!weather.WeatherActive && !fog.IsWeatherActive && activeDelivery.IsValid(),
	"Weather expiry must restore ambient state without destroying a gameplay delivery.");
Check(MathF.Abs(fog.TargetFog.HeightColor.a - fog.BaselineOpacity) < 0.001f,
	"Expired weather must restore native fog baseline.");
passed.Add("weather expiry restores baseline while gameplay delivery survives");

Check(fog.TryStart(), "Direct/dev weather starts must work while gameplay is active.");
await Settle();
Check(activeDelivery.IsValid() && weather.WeatherActive, "Starting weather must preserve existing gameplay.");
var retainedGameplay = gameplayField.GetValue(manager);
round.WeatherSlotRollSeconds.Clear();
weatherField.SetValue(manager, null);
var beforeHotload = manager.ElapsedSeconds;
await Settle();
Check(ReferenceEquals(retainedGameplay, gameplayField.GetValue(manager)),
	"Initializing weather after hotload must preserve the existing gameplay schedule instance.");
Check(round.WeatherSlotRollSeconds.Count == 1
	&& round.WeatherSlotRollSeconds[0] >= beforeHotload + 90f
	&& round.WeatherSlotRollSeconds[0] <= manager.ElapsedSeconds + 180f,
	"An old round must begin its new weather cadence now, not replay past opportunities.");
Check(weather.WeatherActive && activeDelivery.IsValid(), "Schedule hotload must preserve active weather and gameplay objects.");
passed.Add("pre-separation hotload initializes only weather deadlines, preserving both active lifetimes");
round.State = GameState.Ended;
await Settle();
Check(!weather.WeatherActive && !fog.IsWeatherActive, "Round end must clear weather state.");
passed.Add("weather starts during gameplay; round end clears weather");

return new
{
	Passed = passed,
	Scope = "Staged local host using production game scene, scheduler, dispatcher, fog and delivery. Not multiplayer transport or late-join proof."
};

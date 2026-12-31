using Sandbox;

/// <summary>Host-only start/teardown; the network child owns each peer's ambient presentation.</summary>
public sealed class GameWeather : Component
{
	private bool _overlapLogged;

	public bool TryStart(GameEventKind kind)
	{
		var manager = GetComponent<GameManager>();
		if (!Networking.IsHost || !Active || !manager.IsValid() || manager.State != GameState.InProgress
			|| kind is not (GameEventKind.Rain or GameEventKind.Wind))
		{
			Log.Error("Ambient weather requires an enabled controller on the host's active round manager and a rain or wind kind.");
			return false;
		}

		var state = GetComponentInChildren<GameWeatherState>(includeDisabled: true);
		if (state.IsValid() && state.WeatherActive && state.WeatherClock < GameWeatherEnvelope.DurationSeconds)
		{
			if (!_overlapLogged)
			{
				Log.Warning("Ambient rain/wind is already active; the scheduler will retry after it clears.");
				_overlapLogged = true;
			}
			return false;
		}

		if (!state.IsValid())
		{
			var stateObject = new GameObject(
				parent: GameObject,
				enabled: true,
				name: "Ambient Weather State"
			);
			stateObject.NetworkMode = NetworkMode.Object;
			state = stateObject.AddComponent<GameWeatherState>();
			state.Kind = kind;
			state.WeatherClock = 0f;
			state.WeatherActive = true;
			var options = new NetworkSpawnOptions { AlwaysTransmit = true };
			if (!stateObject.NetworkSpawn(options))
			{
				stateObject.Destroy();
				Log.Error("Failed to network-spawn ambient weather state; the scheduler will retry.");
				return false;
			}
		}
		else
		{
			state.Kind = kind;
			state.WeatherClock = 0f;
			state.WeatherActive = true;
		}

		_overlapLogged = false;
		return true;
	}

	protected override void OnDisabled()
	{
		Cleanup();
	}

	protected override void OnDestroy()
	{
		Cleanup();
	}

	private void Cleanup()
	{
		if (Networking.IsHost)
		{
			var state = GetComponentInChildren<GameWeatherState>(includeDisabled: true);
			if (state.IsValid())
			{
				state.WeatherActive = false;
				state.GameObject.Destroy();
			}
		}
	}
}

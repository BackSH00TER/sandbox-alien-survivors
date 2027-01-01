using Sandbox;

/// <summary>Starts independent weather without taking ownership of the scene's sun or sky.</summary>
public sealed class GameOvercast : Component, IGameWeatherAction
{
	public bool IsWeatherActive
	{
		get
		{
			var state = GetComponentInChildren<GameOvercastState>(includeDisabled: true);
			return state.IsValid() && state.WeatherActive && state.WeatherClock < GameFogEnvelope.DurationSeconds;
		}
	}

	public bool TryStart()
	{
		var manager = GetComponent<GameManager>();
		if (!Networking.IsHost || !Active || !manager.IsValid() || manager.State != GameState.InProgress)
		{
			Log.Error("Overcast requires an enabled action on the host's active round manager.");
			return false;
		}

		var actions = GameEventActions.Create(GameObject);
		if (actions.Values.OfType<IGameWeatherAction>().Any(action => action.IsWeatherActive))
		{
			Log.Warning("Weather is already active; overcast will retry after it clears.");
			return false;
		}

		if (!Scene.GetAllComponents<DirectionalLight>().Any(light => light.Active))
		{
			Log.Error("Overcast requires an active directional light to render cloud shadows.");
			return false;
		}

		var state = GetComponentInChildren<GameOvercastState>(includeDisabled: true);
		if (state.IsValid() && !state.Active)
		{
			Log.Error("Overcast state is disabled; enable or remove it before starting weather.");
			return false;
		}
		if (!state.IsValid())
		{
			var stateObject = new GameObject(
				parent: GameObject,
				enabled: true,
				name: "Overcast State"
			);
			stateObject.NetworkMode = NetworkMode.Object;
			state = stateObject.AddComponent<GameOvercastState>();
			state.WeatherClock = 0f;
			state.WeatherActive = true;
			state.PrepareShadows();
			var options = new NetworkSpawnOptions
			{
				AlwaysTransmit = true
			};
			if (!stateObject.NetworkSpawn(options))
			{
				stateObject.Destroy();
				Log.Error("Failed to network-spawn overcast state.");
				return false;
			}
		}
		else
		{
			state.WeatherClock = 0f;
			state.WeatherActive = true;
		}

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
		if (!Networking.IsHost)
		{
			return;
		}

		var state = GetComponentInChildren<GameOvercastState>(includeDisabled: true);
		if (state.IsValid())
		{
			state.WeatherActive = false;
			state.GameObject.Destroy();
		}
	}
}

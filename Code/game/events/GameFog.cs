using Sandbox;

/// <summary>Ramps scene-authored native height fog from ambient mist to thick weather and back.</summary>
public sealed class GameFog : Component, IGameWeatherAction
{
	public const float DurationSeconds = GameFogEnvelope.DurationSeconds;
	public const float FadeSeconds = GameFogEnvelope.FadeSeconds;

	[Property] public Fog TargetFog { get; set; }
	[Property, Range(0f, 1f)] public float BaselineOpacity { get; set; } = 0.04f;
	[Property, Range(0f, 1f)] public float PeakOpacity { get; set; } = 0.75f;

	private bool _configurationLogged;
	private bool _overlapLogged;

	public bool IsWeatherActive
	{
		get
		{
			var weather = GetComponentInChildren<GameFogState>(includeDisabled: true);
			return weather.IsValid() && weather.WeatherActive && weather.WeatherClock < DurationSeconds;
		}
	}

	public bool TryStart()
	{
		var manager = GetComponent<GameManager>();
		if (!Networking.IsHost || !manager.IsValid() || manager.State != GameState.InProgress || !Active)
		{
			Log.Error("Thick fog requires an enabled GameFog on the host's active round manager.");
			return false;
		}
		if (!ValidateConfiguration())
		{
			return false;
		}
		var weather = GetComponentInChildren<GameFogState>(includeDisabled: true);
		if (weather.IsValid() && weather.WeatherActive && weather.WeatherClock < DurationSeconds)
		{
			if (!_overlapLogged)
			{
				Log.Warning("Thick fog is already active; the event scheduler will retry after it clears.");
				_overlapLogged = true;
			}
			return false;
		}

		var actions = GameEventActions.Create(GameObject);
		var ambientActive = actions.Values.Any(action => action is IGameWeatherAction weatherAction && weatherAction.IsWeatherActive);
		if (ambientActive)
		{
			if (!_overlapLogged)
			{
				Log.Warning("Another weather event is already active; thick fog will retry after it clears.");
				_overlapLogged = true;
			}
			return false;
		}

		if (!weather.IsValid())
		{
			// The scene-authored manager is snapshot-only; sync properties need a network object.
			var weatherObject = new GameObject(
				parent: GameObject,
				enabled: true,
				name: "Fog State"
			);
			weatherObject.NetworkMode = NetworkMode.Object;
			weather = weatherObject.AddComponent<GameFogState>();
			weather.WeatherClock = 0f;
			weather.WeatherActive = true;
			var spawnOptions = new NetworkSpawnOptions
			{
				AlwaysTransmit = true
			};
			if (!weather.GameObject.NetworkSpawn(spawnOptions))
			{
				weather.GameObject.Destroy();
				Log.Error("Failed to network-spawn thick fog state.");
				return false;
			}
		}
		else
		{
			weather.WeatherClock = 0f;
			weather.WeatherActive = true;
		}

		_overlapLogged = false;
		return true;
	}

	protected override void OnUpdate()
	{
		var manager = GetComponent<GameManager>();
		var inRound = manager.IsValid() && manager.State == GameState.InProgress;
		var weather = GetComponentInChildren<GameFogState>(includeDisabled: true);
		var weatherActive = weather.IsValid() && weather.WeatherActive;
		float age = weatherActive ? weather.WeatherClock : 0f;
		if (Networking.IsHost && weatherActive && (!inRound || age >= DurationSeconds))
		{
			weather.WeatherActive = false;
			weatherActive = false;
			if (inRound)
			{
				manager.RecordRoundMoment("Thick fog cleared");
			}
		}

		if (!ValidateConfiguration())
		{
			RestoreBaseline();
			return;
		}

		var amount = weatherActive && inRound ? StrengthAt(age) : 0f;
		var opacity = BaselineOpacity + (PeakOpacity - BaselineOpacity) * amount;
		SetOpacity(opacity);
	}

	public static float StrengthAt(float elapsedSeconds)
	{
		return GameFogEnvelope.StrengthAt(elapsedSeconds: elapsedSeconds);
	}

	private bool ValidateConfiguration()
	{
		var valid = TargetFog.IsValid() && TargetFog.Active && TargetFog.FogEnabled && TargetFog.HeightEnabled
			&& float.IsFinite(BaselineOpacity) && BaselineOpacity >= 0f
			&& float.IsFinite(PeakOpacity) && PeakOpacity >= BaselineOpacity && PeakOpacity <= 1f;
		if (!valid && !_configurationLogged)
		{
			Log.Error("GameFog requires enabled native height fog and finite opacities: 0 <= baseline <= peak <= 1.");
		}
		_configurationLogged = !valid;
		return valid;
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
		RestoreBaseline();
		if (Networking.IsHost)
		{
			var weather = GetComponentInChildren<GameFogState>(includeDisabled: true);
			if (weather.IsValid())
			{
				weather.WeatherActive = false;
				weather.GameObject.Destroy();
			}
		}
	}

	private void RestoreBaseline()
	{
		if (TargetFog.IsValid() && float.IsFinite(BaselineOpacity) && BaselineOpacity >= 0f && BaselineOpacity <= 1f)
		{
			SetOpacity(BaselineOpacity);
		}
	}

	private void SetOpacity(float opacity)
	{
		var color = TargetFog.HeightColor;
		color.a = opacity;
		TargetFog.HeightColor = color;
	}
}

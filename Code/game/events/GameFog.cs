using Sandbox;

/// <summary>Ramps scene-authored native height fog from ambient mist to thick weather and back.</summary>
public sealed class GameFog : Component, IGameEventAction
{
	public const float DurationSeconds = 60f;
	public const float FadeSeconds = 20f;

	[Property] public Fog TargetFog { get; set; }
	[Property, Range(0f, 1f)] public float BaselineOpacity { get; set; } = 0.04f;
	[Property, Range(0f, 1f)] public float PeakOpacity { get; set; } = 0.75f;

	[Sync(SyncFlags.FromHost)] private bool WeatherActive { get; set; }
	[Sync(SyncFlags.FromHost)] private TimeSince WeatherClock { get; set; }
	private bool _configurationLogged;
	private bool _overlapLogged;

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
		if (WeatherActive && WeatherClock < DurationSeconds)
		{
			if (!_overlapLogged)
			{
				Log.Warning("Thick fog is already active; the event scheduler will retry after it clears.");
				_overlapLogged = true;
			}
			return false;
		}

		_overlapLogged = false;
		WeatherClock = 0f;
		WeatherActive = true;
		return true;
	}

	protected override void OnUpdate()
	{
		if (!ValidateConfiguration())
		{
			return;
		}

		var manager = GetComponent<GameManager>();
		var inRound = manager.IsValid() && manager.State == GameState.InProgress;
		float age = WeatherClock;
		if (Networking.IsHost && WeatherActive && (!inRound || age >= DurationSeconds))
		{
			WeatherActive = false;
			if (inRound)
			{
				manager.RecordRoundMoment("Thick fog cleared");
			}
		}

		var amount = WeatherActive && inRound ? StrengthAt(age) : 0f;
		var opacity = BaselineOpacity + (PeakOpacity - BaselineOpacity) * amount;
		SetOpacity(opacity);
	}

	public static float StrengthAt(float elapsedSeconds)
	{
		if (!float.IsFinite(elapsedSeconds))
		{
			throw new System.ArgumentOutOfRangeException(nameof(elapsedSeconds), "Fog age must be finite.");
		}
		var fadeIn = elapsedSeconds / FadeSeconds;
		var fadeOut = (DurationSeconds - elapsedSeconds) / FadeSeconds;
		var amount = System.MathF.Min(fadeIn, fadeOut);
		return amount.Clamp(0f, 1f);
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
		if (TargetFog.IsValid() && float.IsFinite(BaselineOpacity) && BaselineOpacity >= 0f && BaselineOpacity <= 1f)
		{
			SetOpacity(BaselineOpacity);
		}
		if (Networking.IsHost)
		{
			WeatherActive = false;
		}
	}

	private void SetOpacity(float opacity)
	{
		var color = TargetFog.HeightColor;
		color.a = opacity;
		TargetFog.HeightColor = color;
	}
}

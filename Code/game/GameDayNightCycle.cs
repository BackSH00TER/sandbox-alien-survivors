using Sandbox;

/// <summary>Owns the cosmetic sun and sky baseline; weather must not overwrite these properties.</summary>
public sealed class GameDayNightCycle : Component
{
	[Property] public DirectionalLight Sun { get; set; }
	[Property] public SkyBox2D Sky { get; set; }
	[Property, Range(10f, 3600f)] public float DurationSeconds { get; set; } = DayNightCycle.DefaultDurationSeconds;

	private DirectionalLight _capturedSun;
	private SkyBox2D _capturedSky;
	private Rotation _dayRotation;
	private Color _dayLight;
	private Color _dayAmbient;
	private Color _daySky;
	private float _dayIntensity;
	private bool _configurationLogged;
	private DirectionalLight _moon;
	private readonly GameNightFixtures _fixtures = new();

	protected override void OnUpdate()
	{
		if (!Sun.IsValid() || !Sun.Active || !Sky.IsValid() || !Sky.Active
			|| !float.IsFinite(DurationSeconds) || DurationSeconds < 10f)
		{
			if (!_configurationLogged)
			{
				Log.Error("Day/night requires a native sun, skybox and finite cycle duration of at least 10 seconds.");
				_configurationLogged = true;
			}
			RestoreBaseline();
			return;
		}

		_configurationLogged = false;
		CaptureBaseline();
		var manager = GetComponent<GameManager>();
		if (!manager.IsValid() || !manager.TimelineReady)
		{
			RestoreBaseline();
			return;
		}

		var round = manager.Round;
		if (Networking.IsHost && !round.DayNightBaselineReady)
		{
			round.DayNightSunRotation = _dayRotation;
			round.DayNightSunColor = _dayLight;
			round.DayNightAmbientColor = _dayAmbient;
			round.DayNightSkyTint = _daySky;
			round.DayNightSunIntensity = _dayIntensity;
			if (round.DayNightDurationSeconds == 0f)
			{
				round.DayNightDurationSeconds = DurationSeconds;
			}
			round.DayNightBaselineReady = true;
		}
		if (!round.DayNightBaselineReady)
		{
			RestoreBaseline();
			return;
		}

		// Late joins may receive an already tinted scene snapshot; use the host's original noon.
		_dayRotation = round.DayNightSunRotation;
		_dayLight = round.DayNightSunColor;
		_dayAmbient = round.DayNightAmbientColor;
		_daySky = round.DayNightSkyTint;
		_dayIntensity = round.DayNightSunIntensity;
		var phase = DayNightCycle.PhaseAt(manager.ElapsedSeconds, round.DayNightDurationSeconds);
		ApplyPhase(phase);
	}

	private void CaptureBaseline()
	{
		if (_capturedSun == Sun && _capturedSky == Sky)
		{
			return;
		}

		RestoreBaseline();
		_capturedSun = Sun;
		_capturedSky = Sky;
		_dayRotation = Sun.WorldRotation;
		_dayLight = Sun.LightColor;
		_dayAmbient = Sun.SkyColor;
		_dayIntensity = Sun.Intensity;
		_daySky = Sky.Tint;
	}

	private void ApplyPhase(float phase)
	{
		var night = DayNightCycle.NightAmountAt(phase);
		_fixtures.Update(scene: Scene, night: night);
		var twilight = DayNightCycle.TwilightAmountAt(phase);
		var warmLight = new Color(
			r: 1f,
			g: 0.6f,
			b: 0.35f
		);
		var coolAmbient = new Color(
			r: _dayAmbient.r * 0.65f,
			g: _dayAmbient.g * 0.75f,
			b: _dayAmbient.b
		);
		var nightSky = new Color(
			r: _daySky.r * 0.12f,
			g: _daySky.g * 0.18f,
			b: _daySky.b * 0.35f
		);
		var twilightSky = new Color(
			r: _daySky.r,
			g: _daySky.g * 0.65f,
			b: _daySky.b * 0.5f
		);
		var skyTint = _daySky + (nightSky - _daySky) * night;
		var dayAngles = _dayRotation.Angles();
		var elevation = dayAngles.pitch * System.MathF.Cos(phase * System.MathF.Tau);
		var sunRotation = Rotation.FromYaw(dayAngles.yaw + phase * 360f)
			* Rotation.FromPitch(elevation) * Rotation.FromRoll(dayAngles.roll);
		Sun.WorldRotation = phase == 0f ? _dayRotation : sunRotation;
		Sun.Intensity = _dayIntensity * (1f - 0.98f * night);
		Sun.LightColor = _dayLight + (warmLight - _dayLight) * twilight;
		Sun.SkyColor = _dayAmbient + (coolAmbient - _dayAmbient) * night;
		Sky.Tint = skyTint + (twilightSky - skyTint) * twilight * 0.6f;
		UpdateMoon(
			phase: phase,
			elevation: elevation,
			night: night
		);
	}

	private void UpdateMoon(
		float phase,
		float elevation,
		float night
	)
	{
		if (!_moon.IsValid())
		{
			var moonObject = new GameObject(
				parent: GameObject,
				enabled: false,
				name: "Night visibility light"
			);
			moonObject.NetworkMode = NetworkMode.Never;
			_moon = moonObject.AddComponent<DirectionalLight>();
			_moon.Intensity = 0f;
			_moon.SkyColor = Color.Black;
			_moon.LightColor = new Color(
				r: 0.55f,
				g: 0.68f,
				b: 1f
			);
			_moon.Shadows = true;
			moonObject.Enabled = true;
		}

		var dayAngles = _dayRotation.Angles();
		_moon.WorldRotation = Rotation.FromYaw(dayAngles.yaw + phase * 360f + 180f) * Rotation.FromPitch(-elevation);
		_moon.Intensity = _dayIntensity * 0.22f * night;
	}

	protected override void OnDisabled()
	{
		RestoreBaseline();
		DestroyMoon();
		_fixtures.Destroy();
	}

	protected override void OnDestroy()
	{
		RestoreBaseline();
		DestroyMoon();
		_fixtures.Destroy();
	}

	private void DestroyMoon()
	{
		if (_moon.IsValid())
		{
			_moon.GameObject.Destroy();
		}
	}

	private void RestoreBaseline()
	{
		_fixtures.Restore();
		if (_moon.IsValid())
		{
			_moon.Intensity = 0f;
		}
		if (_capturedSun.IsValid())
		{
			_capturedSun.WorldRotation = _dayRotation;
			_capturedSun.LightColor = _dayLight;
			_capturedSun.SkyColor = _dayAmbient;
			_capturedSun.Intensity = _dayIntensity;
		}
		if (_capturedSky.IsValid())
		{
			_capturedSky.Tint = _daySky;
		}
	}
}

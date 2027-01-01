using Sandbox;
using System;
using System.Collections.Generic;

/// <summary>Persistent host state with bounded, local-only native weather geometry and audio.</summary>
public sealed class GameWeatherState : Component
{
	[Sync(SyncFlags.FromHost)] public bool WeatherActive { get; set; }
	[Sync(SyncFlags.FromHost)] public TimeSince WeatherClock { get; set; }
	[Sync(SyncFlags.FromHost)] public GameEventKind Kind { get; set; }

	private const int RainCount = 256;
	private const int SnowCount = 192;
	private const int WispCount = 16;
	private const int PuddleCount = 32;
	private const int SampleRate = 22050;
	private readonly List<LineRenderer> _rain = new();
	private readonly List<Vector3> _rainOffsets = new();
	private readonly List<LineRenderer> _snowflakes = new();
	private readonly List<Vector3> _snowOffsets = new();
	private GameSnowSurface _snowSurface;
	private readonly List<LineRenderer> _wisps = new();
	private readonly List<Decal> _puddles = new();
	private GameObject _visualRoot;
	private DecalDefinition _puddleDefinition;
	private Vector3 _groundCenter;
	private SoundStream _audio;
	private SoundHandle _sound;
	private float _queuedAudioSeconds;
	private float _filteredNoise;
	private readonly Random _audioRandom = new(165);
	private GameEventKind _visualKind;

	protected override void OnUpdate()
	{
		var manager = GetComponentInParent<GameManager>();
		var inRound = manager.IsValid() && manager.State == GameState.InProgress;
		float age = WeatherClock;
		if (Networking.IsHost && WeatherActive && (!inRound || age >= GameWeatherEnvelope.DurationSeconds))
		{
			WeatherActive = false;
			if (inRound)
			{
				var label = GameEventCatalog.Get(Kind).Label;
				manager.RecordRoundMoment($"{label} cleared");
			}
		}

		if (!WeatherActive || !inRound)
		{
			CleanupVisuals();
			return;
		}

		if (!Scene.Camera.IsValid())
		{
			return;
		}

		if (_visualRoot.IsValid() && _visualKind != Kind)
		{
			CleanupVisuals();
		}

		if (!_visualRoot.IsValid())
		{
			BuildVisuals();
		}

		var strength = GameWeatherEnvelope.StrengthAt(age);
		UpdateLines(age: age, strength: strength);
		UpdatePuddles(age);
		if (_snowSurface.IsValid())
		{
			var coverage = GameWeatherEnvelope.SnowCoverageAt(age);
			_snowSurface.UpdateCoverage(center: _groundCenter, amount: coverage);
		}
		UpdateAudio(strength);
	}

	private void BuildVisuals()
	{
		_visualKind = Kind;
		_visualRoot = new GameObject(
			parent: GameObject,
			enabled: true,
			name: "Local Weather"
		);
		_visualRoot.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		var cameraPosition = Scene.Camera.WorldPosition;
		var ground = Scene.Trace.FromTo(cameraPosition, cameraPosition + Scene.Camera.WorldRotation.Forward * 4000f).IgnoreDynamic().Run();
		_groundCenter = ground.Hit ? ground.EndPosition : cameraPosition + Vector3.Down * 1000f;

		if (Kind == GameEventKind.Rain)
		{
			for (var index = 0; index < RainCount; index++)
			{
				var rain = CreateLine(name: "Raindrop", width: 1.2f);
				_rain.Add(rain);
				var offset = new Vector3(
					x: Sample(index: index, salt: 1) * 900f,
					y: Sample(index: index, salt: 2) * 900f,
					z: Sample(index: index, salt: 3) * 240f
				);
				_rainOffsets.Add(offset);
			}
			BuildPuddles();
		}

		if (Kind == GameEventKind.Snow)
		{
			_snowSurface = _visualRoot.AddComponent<GameSnowSurface>();
			for (var index = 0; index < SnowCount; index++)
			{
				var snowflake = CreateLine(name: "Snowflake", width: 2.5f);
				_snowflakes.Add(snowflake);
				var offset = new Vector3(
					x: Sample(index: index, salt: 4) * 1400f,
					y: Sample(index: index, salt: 5) * 1400f,
					z: Sample(index: index, salt: 6) * 500f
				);
				_snowOffsets.Add(offset);
			}
		}

		for (var index = 0; index < WispCount; index++)
		{
			var wisp = CreateLine(name: "Wind Wisp", width: 1f);
			_wisps.Add(wisp);
		}

		_audio = new SoundStream(SampleRate, 1);
		_sound = _audio.Play();
		_sound.SpacialBlend = 0f;
		_sound.Volume = 0f;
	}

	private LineRenderer CreateLine(string name, float width)
	{
		var lineObject = new GameObject(
			parent: _visualRoot,
			enabled: true,
			name: name
		);
		lineObject.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		var line = lineObject.AddComponent<LineRenderer>();
		line.UseVectorPoints = true;
		line.VectorPoints = new List<Vector3> { Vector3.Zero, Vector3.Zero, Vector3.Zero };
		line.Width = new Curve(
			new Curve.Frame(0f, 0f),
			new Curve.Frame(0.5f, width),
			new Curve.Frame(1f, 0f)
		);
		line.Opaque = false;
		line.Additive = false;
		line.CastShadows = false;
		line.Lighting = false;
		return line;
	}

	private void UpdateLines(float age, float strength)
	{
		var cameraPosition = Scene.Camera.WorldPosition;
		var cameraForward = Scene.Camera.WorldRotation.Forward;
		var distanceToGround = cameraForward.z < -0.01f ? (_groundCenter.z - cameraPosition.z) / cameraForward.z : 0f;
		var center = (cameraPosition + cameraForward * distanceToGround).WithZ(_groundCenter.z);
		if ((center - _groundCenter).Length > 650f)
		{
			foreach (var puddle in _puddles)
			{
				puddle.GameObject.Destroy();
			}
			_puddles.Clear();
			var ground = Scene.Trace.FromTo(cameraPosition, cameraPosition + cameraForward * 4000f).IgnoreDynamic().Run();
			_groundCenter = ground.Hit ? ground.EndPosition : center;
			if (Kind == GameEventKind.Rain)
			{
				BuildPuddles();
			}
		}
		var drift = new Vector3(
			x: 90f,
			y: 35f,
			z: 0f
		);
		for (var index = 0; index < _rain.Count; index++)
		{
			var line = _rain[index];
			line.Enabled = index < RainCount * strength;
			if (!line.Enabled)
			{
				continue;
			}
			var offset = _rainOffsets[index];
			var fall = (age * 720f + offset.z) % 240f;
			var position = center + new Vector3(
				x: ((offset.x + age * drift.x) % 900f) - 450f,
				y: ((offset.y + age * drift.y) % 900f) - 450f,
				z: 260f - fall
			);
			var tail = Vector3.Up * (12f + strength * 20f) - drift * 0.08f;
			line.VectorPoints[0] = position;
			line.VectorPoints[1] = position + tail * 0.5f;
			line.VectorPoints[2] = position + tail;
			line.Color = new Color(
				r: 0.65f,
				g: 0.8f,
				b: 0.95f,
				a: 0.3f + strength * 0.35f
			);
		}

		for (var index = 0; index < _snowflakes.Count; index++)
		{
			var line = _snowflakes[index];
			line.Enabled = index < SnowCount * strength;
			if (!line.Enabled)
			{
				continue;
			}
			var offset = _snowOffsets[index];
			var phase = age * (0.7f + index % 4 * 0.15f) + index;
			var position = center + new Vector3(
				x: ((offset.x + age * 28f) % 1400f) - 700f + MathF.Sin(phase) * 18f,
				y: ((offset.y + age * 12f) % 1400f) - 700f + MathF.Cos(phase * 0.8f) * 14f,
				z: 520f - (age * 65f + offset.z) % 500f
			);
			line.VectorPoints[0] = position;
			line.VectorPoints[1] = position + Vector3.Up * 1.2f;
			line.VectorPoints[2] = position + Vector3.Up * 2.4f;
			line.Color = Color.White.WithAlpha(0.45f + strength * 0.45f);
		}

		for (var index = 0; index < _wisps.Count; index++)
		{
			var phase = (age * (0.3f + strength * 0.3f) + index * 0.37f) % 1f;
			var position = center + new Vector3(
				x: phase * 1800f - 900f,
				y: (index * 313f % 1800f) - 900f,
				z: 35f + index % 4 * 35f
			);
			var line = _wisps[index];
			line.VectorPoints[0] = position;
			line.VectorPoints[1] = position + drift * 0.9f + Vector3.Up * MathF.Sin(phase * MathF.PI) * 12f;
			line.VectorPoints[2] = position + drift * 1.8f;
			var opacity = MathF.Sin(phase * MathF.PI) * strength * 0.22f;
			line.Color = Color.White.WithAlpha(opacity);
		}
	}

	private static float Sample(int index, int salt)
	{
		var value = Math.Sin(index * 12.9898 + salt * 78.233) * 43758.5453;
		return (float)(value - Math.Floor(value));
	}

	private void BuildPuddles()
	{
		_puddleDefinition ??= CreatePuddleDefinition();
		for (var index = 0; index < PuddleCount; index++)
		{
			var above = _groundCenter + new Vector3(
				x: (index % 6 - 2.5f) * 270f,
				y: (index / 6 - 2.5f) * 270f,
				z: 400f
			);
			var ground = Scene.Trace.FromTo(above, above + Vector3.Down * 800f).IgnoreDynamic().Run();
			if (!ground.Hit || ground.StartedSolid || ground.Normal.z < 0.9f)
			{
				continue;
			}

			var puddleObject = new GameObject(
				parent: _visualRoot,
				enabled: true,
				name: "Rain Puddle"
			);
			puddleObject.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
			puddleObject.WorldPosition = ground.EndPosition + ground.Normal * 1f;
			puddleObject.WorldRotation = Rotation.LookAt(-ground.Normal);
			var decal = puddleObject.AddComponent<Decal>();
			decal.Decals = new List<DecalDefinition> { _puddleDefinition };
			decal.Depth = 6f;
			decal.Transient = true;
			_puddles.Add(decal);
		}
	}

	private void UpdatePuddles(float age)
	{
		var wetness = GameWeatherEnvelope.WetnessAt(age);
		for (var index = 0; index < _puddles.Count; index++)
		{
			var puddle = _puddles[index];
			puddle.Size = Vector2.One * (2f + index % 3) * wetness;
			puddle.ColorTint = Color.White.WithAlpha(wetness * 0.7f);
		}
	}

	private static DecalDefinition CreatePuddleDefinition()
	{
		const int size = 64;
		var color = new byte[size * size * 4];
		var roughness = new byte[color.Length];
		for (var y = 0; y < size; y++)
		{
			for (var x = 0; x < size; x++)
			{
				var dx = (x + 0.5f - size / 2f) / (size * 0.48f);
				var dy = (y + 0.5f - size / 2f) / (size * 0.35f);
				var radius = MathF.Sqrt(dx * dx + dy * dy);
				var edge = 1f + MathF.Sin(MathF.Atan2(dy, dx) * 5f) * 0.08f;
				var alpha = (byte)(Math.Clamp((edge - radius) * 12f, 0f, 1f) * 255f);
				var offset = (y * size + x) * 4;
				color[offset] = 24;
				color[offset + 1] = 34;
				color[offset + 2] = 42;
				color[offset + 3] = alpha;
				// Native decal R/M/AO channels: low roughness, nonmetallic, no added occlusion.
				roughness[offset] = 12;
				roughness[offset + 1] = 0;
				roughness[offset + 2] = 255;
				roughness[offset + 3] = alpha;
			}
		}

		return new DecalDefinition
		{
			ColorTexture = Texture.Create(size, size).WithData(color).WithMips().Finish(),
			RoughMetalOcclusionTexture = Texture.Create(size, size).WithData(roughness).WithMips().Finish(),
			ColorMix = 1f,
			Width = 64f,
			Height = 64f
		};
	}

	private void UpdateAudio(float strength)
	{
		var volume = Kind switch
		{
			GameEventKind.Rain => 0.3f,
			GameEventKind.Snow => 0.07f,
			_ => 0.2f
		};
		_sound.Volume = strength * volume;
		_queuedAudioSeconds -= Time.Delta;
		if (_queuedAudioSeconds > 0.1f)
		{
			return;
		}

		var samples = new short[SampleRate / 4];
		var smoothing = Kind == GameEventKind.Rain ? 0.45f : 0.025f;
		for (var index = 0; index < samples.Length; index++)
		{
			var noise = (float)_audioRandom.NextDouble() * 2f - 1f;
			_filteredNoise += (noise - _filteredNoise) * smoothing;
			samples[index] = (short)(_filteredNoise * 16000f);
		}
		_audio.WriteData(samples.AsSpan());
		_queuedAudioSeconds = MathF.Max(0f, _queuedAudioSeconds) + 0.25f;
	}

	protected override void OnDisabled()
	{
		CleanupVisuals();
	}

	protected override void OnDestroy()
	{
		CleanupVisuals();
	}

	private void CleanupVisuals()
	{
		if (_visualRoot.IsValid())
		{
			_visualRoot.Destroy();
		}
		_rain.Clear();
		_rainOffsets.Clear();
		_snowflakes.Clear();
		_snowOffsets.Clear();
		_snowSurface = null;
		_wisps.Clear();
		_puddles.Clear();
		_sound?.Stop();
		_sound = null;
		_audio?.Close();
		_audio = null;
		_queuedAudioSeconds = 0f;
		_filteredNoise = 0f;
	}
}

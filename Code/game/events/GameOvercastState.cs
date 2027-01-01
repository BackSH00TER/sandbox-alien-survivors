using Sandbox;

/// <summary>Replicated age drives each peer's local native cloud-shadow projection.</summary>
public sealed class GameOvercastState : Component
{
	[Sync(SyncFlags.FromHost)] public bool WeatherActive { get; set; }
	[Sync(SyncFlags.FromHost)] public TimeSince WeatherClock { get; set; }

	private LightModulator _shadows;
	private Texture _cloudTexture;

	public void PrepareShadows()
	{
		if (_shadows.IsValid())
		{
			return;
		}

		var pixels = GameOvercastClouds.CreatePixels();
		_cloudTexture = Texture.Create(
			width: GameOvercastClouds.TextureSize,
			height: GameOvercastClouds.TextureSize
		).WithData(pixels).WithMips().Finish();
		var plane = new GameObject(
			parent: GameObject,
			enabled: false,
			name: "Cloud Shadows"
		);
		plane.NetworkMode = NetworkMode.Never;
		plane.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		plane.WorldPosition = WorldPosition + Vector3.Up * 8192f;
		plane.WorldRotation = new Angles(
			pitch: 90f,
			yaw: 0f,
			roll: 0f
		).ToRotation();
		_shadows = plane.AddComponent<LightModulator>();
		_shadows.Texture = _cloudTexture;
		_shadows.Infinite = true;
		_shadows.TwoSided = true;
		_shadows.WorldSizedUVs = true;
		_shadows.Tiling = new Vector2(128f / 1800f);
		_shadows.Effect = LightModulator.ModulationEffect.CloudShadows;
		_shadows.BlendMode = LightModulator.ModulationBlendMode.Darken;
		// Freeze the camera clock; the replicated age supplies the shader's time offset.
		_shadows.CloudShadowSpeed = 0f;
		_shadows.CloudShadowDepth = 1f;
		_shadows.CloudShadowLayerScale = 1.7f;
		_shadows.Tint = new Color(
			r: 0.96f,
			g: 0.98f,
			b: 1f
		);
		_shadows.Strength = 0f;
		plane.Enabled = true;
	}

	protected override void OnUpdate()
	{
		var manager = GetComponentInParent<GameManager>();
		var inRound = manager.IsValid() && manager.State == GameState.InProgress;
		float age = WeatherActive ? WeatherClock : 0f;
		if (Networking.IsHost && WeatherActive && (!inRound || age >= GameFogEnvelope.DurationSeconds))
		{
			WeatherActive = false;
			if (inRound)
			{
				manager.RecordRoundMoment("Clouds cleared");
			}
		}

		if (!WeatherActive || !inRound)
		{
			RestoreLighting();
			return;
		}

		PrepareShadows();
		_shadows.Strength = GameOvercastClouds.ShadowStrengthAt(age);
		_shadows.CloudShadowTimeOffset = age * 0.4f;
	}

	protected override void OnDisabled()
	{
		RestoreLighting();
		if (Networking.IsHost)
		{
			WeatherActive = false;
		}
	}

	protected override void OnDestroy()
	{
		RestoreLighting();
	}

	private void RestoreLighting()
	{
		if (_shadows.IsValid())
		{
			_shadows.Strength = 0f;
			_shadows.GameObject.Destroy();
		}
		_shadows = null;
		_cloudTexture?.Dispose();
		_cloudTexture = null;
	}
}

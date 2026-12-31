using Sandbox;

/// <summary>
/// A thrown grenade simulated by the host. The first impact starts its fuse: frags keep bouncing,
/// stickies hold onto whatever they touched. The shared explosion effect owns the fuse, warning ring and blast.
/// </summary>
public sealed class GameGrenade : Component
{
	private const float CollisionRadius = 5f;
	private const float ThrowHeight = 56f;
	private const float MaxFlightSeconds = 4f;
	private const float SpinDegreesPerSecond = 540f;
	private const float VisualScale = 1.4f;
	private const float FireballSeconds = 0.35f;
	private const float FireballRadiusFraction = 0.45f;

	[Sync(SyncFlags.FromHost)] public GrenadeKind Kind { get; private set; }
	[Sync(SyncFlags.FromHost)] private bool IsArmed { get; set; }

	private GamePlayer _thrower;
	private Vector3 _velocity;
	private bool _stopped;
	private float _thrownAt;
	private GameObject _stuckTo;
	private Vector3 _stuckOffset;
	private GameObject _visual;
	private ModelRenderer _renderer;
	private GameExplosionEffect _explosion;
	private float? _explodedAt;

	/// <summary>Host only. Throws a grenade from the player so it lands on the target point.</summary>
	public static bool Throw(
		GamePlayer thrower,
		GrenadeKind kind,
		Vector3 target
	)
	{
		if (!Networking.IsHost)
		{
			Log.Error("Grenades must be thrown on the host.");
			return false;
		}

		var origin = thrower.WorldPosition + Vector3.Up * ThrowHeight;
		var landing = GrenadeFlight.ClampTarget(origin: origin, target: target);
		var obj = new GameObject(true, "Grenade");
		obj.WorldPosition = origin;
		var grenade = obj.AddComponent<GameGrenade>();
		grenade.Kind = kind;
		grenade._thrower = thrower;
		grenade._velocity = GrenadeFlight.LaunchVelocity(origin: origin, target: landing);
		grenade._thrownAt = Time.Now;
		if (!obj.NetworkSpawn())
		{
			obj.Destroy();
			Log.Error("Failed to network-spawn grenade.");
			return false;
		}

		GameSounds.Broadcast(path: GameSounds.GrenadeThrow, position: origin);
		return true;
	}

	protected override void OnStart()
	{
		var definition = GameGrenadeCatalog.Get(Kind);
		_visual = new GameObject(
			parent: GameObject,
			enabled: true,
			name: "Grenade Visual"
		);
		_visual.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		_visual.LocalScale = VisualScale;
		_renderer = _visual.AddComponent<ModelRenderer>();
		_renderer.Model = Model.Load(definition.ModelPath);
		if (definition.Sticks)
		{
			var light = _visual.AddComponent<PointLight>();
			light.Radius = 90f;
			light.Shadows = false;
			light.LightColor = definition.GlowColor * 3f;
		}
	}

	protected override void OnUpdate()
	{
		if (!_visual.IsValid())
		{
			return;
		}

		if (!IsArmed)
		{
			_visual.LocalRotation = Rotation.FromPitch(Time.Now * SpinDegreesPerSecond);
			return;
		}

		if (!_explosion.IsValid())
		{
			_explosion = GetComponent<GameExplosionEffect>();
		}

		if (_explosion.IsValid() && _explosion.HasExploded)
		{
			UpdateFireball();
			return;
		}

		_visual.LocalScale = VisualScale * (1f + 0.2f * System.MathF.Sin(Time.Now * 30f));
	}

	// Each client times its own fireball: a glowing ball that bursts outward, then collapses.
	private void UpdateFireball()
	{
		var definition = GameGrenadeCatalog.Get(Kind);
		if (_explodedAt == null)
		{
			_explodedAt = Time.Now;
			_renderer.Model = Model.Load("models/dev/sphere.vmdl");
			_renderer.MaterialOverride = Material.Load("materials/mat_grenade_blast.vmat");
			_renderer.Tint = definition.GlowColor;
			_renderer.RenderType = ModelRenderer.ShadowRenderType.Off;
		}

		var progress = ((Time.Now - _explodedAt.Value) / FireballSeconds).Clamp(0f, 1f);
		var size = System.MathF.Sin(System.MathF.Sqrt(progress) * System.MathF.PI);
		var diameter = definition.BlastRadius * FireballRadiusFraction * 2f * size;
		_visual.LocalScale = diameter / _renderer.Model.Bounds.Size.x;
		_visual.Enabled = progress < 1f;
	}

	protected override void OnFixedUpdate()
	{
		if (!Networking.IsHost || IsProxy)
		{
			return;
		}

		var gameManager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		if (gameManager.IsValid() && gameManager.State != GameState.InProgress)
		{
			GameObject.Destroy();
			return;
		}

		if (_explosion.IsValid() && _explosion.HasExploded)
		{
			return;
		}

		if (_stopped)
		{
			FollowStuckTarget();
			return;
		}

		Fly();
		if (!IsArmed && Time.Now >= _thrownAt + MaxFlightSeconds)
		{
			Arm();
		}
	}

	private void Fly()
	{
		var start = WorldPosition;
		var end = GrenadeFlight.Step(
			position: start,
			velocity: ref _velocity,
			seconds: Time.Delta
		);
		var trace = CreateCollisionTrace().Sphere(
			radius: CollisionRadius,
			from: start,
			to: end
		).Run();
		if (!trace.Hit && !trace.StartedSolid)
		{
			WorldPosition = end;
			return;
		}

		WorldPosition = trace.EndPosition;
		var definition = GameGrenadeCatalog.Get(Kind);
		if (definition.Sticks)
		{
			StickTo(trace.GameObject);
		}
		else if (trace.StartedSolid)
		{
			_stopped = true;
		}
		else
		{
			_velocity = GrenadeFlight.Bounce(velocity: _velocity, normal: trace.Normal);
			_stopped = _velocity == Vector3.Zero;
			// Clear the surface so the next sweep does not start inside it.
			WorldPosition += trace.Normal * 0.5f;
			if (!_stopped)
			{
				GameSounds.Broadcast(path: GameSounds.GrenadeBounce, position: WorldPosition);
			}
		}

		if (!IsArmed)
		{
			Arm();
		}
	}

	private SceneTrace CreateCollisionTrace()
	{
		// Enemy movement bodies are far slimmer than their models, so grenades also test the enemy hitboxes.
		var trace = Scene.Trace.IgnoreGameObjectHierarchy(GameObject)
			.WithoutTags(GameEntity.PlayerCollisionTag, GameEntity.EnemyRagdollCollisionTag)
			.UseHitboxes();
		if (!IsArmed)
		{
			return trace;
		}

		// After its first impact a frag only bounces off the world, so a crowd cannot juggle it.
		foreach (var enemy in Scene.GetAllComponents<GameEnemy>())
		{
			trace = trace.IgnoreGameObjectHierarchy(enemy.GameObject);
		}

		return trace;
	}

	private void StickTo(GameObject hitObject)
	{
		_stopped = true;
		var entity = hitObject.IsValid() ? hitObject.GetComponentInParent<GameEntity>() : null;
		if (entity.IsValid())
		{
			_stuckTo = entity.GameObject;
			_stuckOffset = _stuckTo.WorldRotation.Inverse * (WorldPosition - _stuckTo.WorldPosition);
		}

		GameSounds.Broadcast(path: GameSounds.GrenadeStick, position: WorldPosition);
	}

	// Following instead of parenting keeps the grenade alive when its target dies and is removed.
	private void FollowStuckTarget()
	{
		if (_stuckTo.IsValid())
		{
			WorldPosition = _stuckTo.WorldPosition + _stuckTo.WorldRotation * _stuckOffset;
		}
	}

	private void Arm()
	{
		IsArmed = true;
		var definition = GameGrenadeCatalog.Get(Kind);
		var settings = new DamageEffectSettings(
			type: GameDamageType.Explosive,
			applicationChance: 1f,
			duration: definition.FuseSeconds,
			damagePerSecond: 0f,
			maxStacks: 1,
			spreadChance: 0f,
			spreadRadius: 0f,
			instantDamage: definition.Damage,
			blastRadius: definition.BlastRadius
		);
		GameExplosionEffect.Apply(
			origin: GameObject,
			settings: settings,
			attacker: _thrower,
			destroyOriginAfterExplosion: true
		);
		_explosion = GetComponent<GameExplosionEffect>();
	}
}

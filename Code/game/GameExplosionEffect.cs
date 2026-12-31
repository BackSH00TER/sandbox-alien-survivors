using Sandbox;

/// <summary>
/// A shared host-authoritative explosion effect, with a client-visible fuse and area blast.
/// Blasts caused by a player spare players and can break crates and dropships, like their bullets.
/// </summary>
public sealed class GameExplosionEffect : Component
{
	[Sync(SyncFlags.FromHost)] public float FuseDuration { get; set; }
	[Sync(SyncFlags.FromHost)] public float BlastRadius { get; set; }
	[Sync(SyncFlags.FromHost)] public float BlastDamage { get; set; }
	[Sync(SyncFlags.FromHost)] private float DetonationTime { get; set; }
	[Sync(SyncFlags.FromHost)] public bool HasExploded { get; private set; }
	[Sync(SyncFlags.FromHost)] private float ExplosionTime { get; set; }
	[Sync(SyncFlags.FromHost)] private bool DestroyOriginAfterExplosion { get; set; }
	[Sync(SyncFlags.FromHost)] private bool IsPlayerBlast { get; set; }

	private const float BlastVisualDuration = 0.4f;
	// Red rings are the ones a player has to get out of.
	private static readonly Color DangerColor = new(
		r: 1f,
		g: 0.15f,
		b: 0.02f
	);
	private static readonly Color PlayerBlastColor = new(
		r: 0.1f,
		g: 0.55f,
		b: 1f
	);
	private GameObject _visual;
	private LineRenderer _ring;
	private PointLight _light;
	private GameEntity _attacker;
	private bool _blastHeard;

	public static void Apply(
		GameObject origin,
		DamageEffectSettings settings,
		GameEntity attacker = null,
		bool destroyOriginAfterExplosion = false
	)
	{
		if (!Networking.IsHost || !origin.IsValid() || settings == null || !settings.IsExplosion)
		{
			Log.Error("Applying an explosion requires the host, a valid origin and explosion effect settings.");
			return;
		}

		var explosion = origin.AddComponent<GameExplosionEffect>();
		explosion.FuseDuration = settings.Duration;
		explosion.BlastRadius = settings.BlastRadius;
		explosion.BlastDamage = settings.InstantDamage;
		explosion.DestroyOriginAfterExplosion = destroyOriginAfterExplosion;
		explosion.IsPlayerBlast = attacker is GamePlayer;
		explosion._attacker = attacker;
		RefreshForClients(origin: origin, explosion: explosion);
	}

	protected override void OnStart()
	{
		if (Networking.IsHost && !IsProxy)
		{
			DetonationTime = Time.Now + System.MathF.Max(0.1f, FuseDuration);
		}

		_visual = new GameObject(
			parent: GameObject,
			enabled: true,
			name: "Explosion Warning"
		);
		_visual.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		_ring = _visual.AddComponent<LineRenderer>();
		_ring.UseVectorPoints = true;
		_ring.VectorPoints = new List<Vector3>();
		for (var i = 0; i <= 48; i++)
		{
			_ring.VectorPoints.Add(Vector3.Zero);
		}

		_ring.Width = 4f;
		_ring.Lighting = false;
		_ring.CastShadows = false;
		_ring.Opaque = false;
		_ring.Additive = true;

		_light = _visual.AddComponent<PointLight>();
		_light.Radius = BlastRadius;
		_light.Shadows = false;
	}

	protected override void OnUpdate()
	{
		if (HasExploded && !_blastHeard)
		{
			_blastHeard = true;
			GameSounds.Play(path: GameSounds.Explosion, position: WorldPosition);
		}

		if (!_ring.IsValid())
		{
			return;
		}

		var progress = HasExploded
			? ((Time.Now - ExplosionTime) / BlastVisualDuration).Clamp(0f, 1f) : 0f;
		var pulse = 0.5f + 0.5f * System.MathF.Sin(Time.Now * 24f);
		var alpha = HasExploded ? 1f - progress : 0.4f + pulse * 0.6f;
		var dangerColor = HasExploded ? DangerColor.WithGreen(0.65f) : DangerColor;
		var color = IsPlayerBlast ? PlayerBlastColor : dangerColor;
		_ring.Color = color.WithAlpha(alpha);
		_ring.Width = HasExploded ? 12f * (1f - progress) : 3f + pulse * 3f;
		var lightColor = IsPlayerBlast ? PlayerBlastColor : DangerColor.WithGreen(0.3f);
		_light.LightColor = lightColor * alpha * (HasExploded ? 4f : 1f);
		var radius = BlastRadius * (HasExploded ? progress : 1f);
		var center = WorldPosition + Vector3.Up * 4f;
		for (var i = 0; i < _ring.VectorPoints.Count; i++)
		{
			var angle = i * (System.MathF.PI * 2f / (_ring.VectorPoints.Count - 1));
			var direction = new Vector3(
				x: System.MathF.Cos(angle),
				y: System.MathF.Sin(angle),
				z: 0f
			);
			_ring.VectorPoints[i] = center + direction * radius;
		}
	}

	protected override void OnFixedUpdate()
	{
		if (!Networking.IsHost || IsProxy)
		{
			return;
		}

		var gameManager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		if (gameManager != null && gameManager.State != GameState.InProgress)
		{
			Finish();
			return;
		}

		if (HasExploded)
		{
			if (Time.Now >= ExplosionTime + BlastVisualDuration)
			{
				Finish();
			}

			return;
		}

		if (Time.Now < DetonationTime)
		{
			return;
		}

		HasExploded = true;
		ExplosionTime = Time.Now;
		ApplyBlastDamage();
	}

	private void Finish()
	{
		if (DestroyOriginAfterExplosion)
		{
			GameObject.Destroy();
		}
		else
		{
			var origin = GameObject;
			Destroy();
			RefreshForClients(origin: origin, explosion: this);
		}
	}

	/// <summary>Clients only learn that a component was added to or removed from a spawned object when it is refreshed.</summary>
	private static void RefreshForClients(GameObject origin, GameExplosionEffect explosion)
	{
		if (origin.Network.Active)
		{
			origin.Network.Refresh(explosion);
		}
	}

	private void ApplyBlastDamage()
	{
		var center = WorldPosition + Vector3.Up * GameWeaponProjectile.CollisionHeight;
		// Death can spawn more objects, so snapshot targets before applying damage.
		var targets = Scene.GetAllComponents<GameEntity>().ToArray();
		var blastTrace = Scene.Trace.IgnoreGameObjectHierarchy(GameObject);
		foreach (var target in targets)
		{
			if (target is GameEnemy or GamePlayer)
			{
				blastTrace = blastTrace.IgnoreGameObjectHierarchy(target.GameObject);
			}
		}

		foreach (var target in targets)
		{
			if (!target.IsValid() || !target.Active || !target.CanTakeDamage || target.Health <= 0f
				|| !CanBlast(target))
			{
				continue;
			}

			var targetPosition = target.WorldPosition + Vector3.Up * GameWeaponProjectile.CollisionHeight;
			var targetTrace = blastTrace;
			if (target is GameSupplyCrate or GameDropship)
			{
				// Large props are hit at their nearest point, and must not shield themselves.
				var bounds = target.GameObject.GetBounds();
				targetPosition = bounds.ClosestPoint(center);
				targetTrace = blastTrace.IgnoreGameObjectHierarchy(target.GameObject);
			}

			var offset = targetPosition - center;
			if (offset.LengthSquared > BlastRadius * BlastRadius)
			{
				continue;
			}

			var trace = targetTrace.FromTo(center, targetPosition).Run();
			if (trace.Hit || trace.StartedSolid)
			{
				continue;
			}

			var hitDirection = offset.LengthSquared > 0.001f ? offset.Normal : Vector3.Up;
			var attacker = _attacker.IsValid() ? _attacker : null;
			if (target is GameEnemy enemy && attacker is GamePlayer player)
			{
				enemy.SetAggroTarget(player);
			}

			target.TakeDamage(
				amount: BlastDamage,
				hitDirection: hitDirection,
				type: GameDamageType.Explosive,
				attacker: attacker
			);
		}
	}

	private bool CanBlast(GameEntity target)
	{
		if (target is GameEnemy)
		{
			return true;
		}

		return IsPlayerBlast ? target is GameSupplyCrate or GameDropship : target is GamePlayer;
	}

	protected override void OnDisabled()
	{
		if (_visual.IsValid())
		{
			_visual.Destroy();
		}
	}
}

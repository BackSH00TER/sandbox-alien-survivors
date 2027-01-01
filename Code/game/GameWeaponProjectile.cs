using Sandbox;

/// <summary>
/// A bullet simulated by whoever fired it: the owning client for players, the host for enemies.
/// The object travels along its collision path; only the visual starts at the muzzle.
/// </summary>
public sealed class GameWeaponProjectile : Component
{
	public const float CollisionHeight = 36f;
	[Sync] public GameEntity Shooter { get; private set; }
	[Sync] private bool IsEnemyProjectile { get; set; }
	[Sync] public Vector3 Direction { get; private set; }
	[Sync] public float Speed { get; private set; }
	[Sync] public float Radius { get; private set; }
	[Sync] public bool ShowHitbox { get; private set; }
	[Sync] private Vector3 SpawnPosition { get; set; }
	[Sync] private float MuzzleHeight { get; set; }
	[Sync] private float ConvergeDistance { get; set; }
	[Sync] public GameDamageType EffectType { get; private set; } = GameDamageType.Physical;

	private float _damage;
	private float _remainingRange;
	private bool _finished;
	private GameObject _visual;
	private GameBulletModifiers _modifiers = new();
	private int _remainingPierces;
	private bool _piercing;
	private readonly HashSet<GameObject> _hitObjects = new();

	public static void Spawn(
		GamePlayer shooter,
		GameWeaponDefinition weapon,
		Vector3 position,
		Vector3 direction,
		float range,
		float convergeDistance,
		float damageMultiplier = 1f
	)
	{
		Spawn(
			shooter: shooter,
			position: position,
			direction: direction,
			damage: weapon.Damage * damageMultiplier,
			speed: weapon.ProjectileSpeed,
			radius: weapon.ProjectileRadius,
			range: range,
			convergeDistance: convergeDistance
		);
	}

	public static void SpawnEnemy(
		GameEnemy shooter,
		Vector3 position,
		Vector3 direction,
		float damage,
		float speed,
		float radius,
		float range
	)
	{
		Spawn(
			shooter: shooter,
			position: position,
			direction: direction,
			damage: damage,
			speed: speed,
			radius: radius,
			range: range,
			convergeDistance: 0f
		);
	}

	public static void SpawnCompanion(
		GameSurvivor shooter,
		GameWeaponDefinition weapon,
		Vector3 position,
		Vector3 direction
	)
	{
		if (!Networking.IsHost || !shooter.IsValid() || !shooter.IsRecruited || shooter.IsDead)
		{
			Log.Error("Companion shots require a living recruited survivor on the host.");
			return;
		}

		SpawnAlly(
			shooter: shooter,
			position: position,
			direction: direction,
			damage: weapon.Damage,
			speed: weapon.ProjectileSpeed,
			radius: weapon.ProjectileRadius,
			range: weapon.Range
		);
	}

	public static void SpawnAlly(
		GameEntity shooter,
		Vector3 position,
		Vector3 direction,
		float damage,
		float speed,
		float radius,
		float range
	)
	{
		if (!Networking.IsHost || !shooter.IsValid() || !shooter.Active || shooter.Health <= 0f)
		{
			Log.Error("Allied shots require a valid, active, living shooter on the host.");
			return;
		}

		Spawn(
			shooter: shooter,
			position: position,
			direction: direction,
			damage: damage,
			speed: speed,
			radius: radius,
			range: range,
			convergeDistance: 0f
		);
	}

	private static void Spawn(
		GameEntity shooter,
		Vector3 position,
		Vector3 direction,
		float damage,
		float speed,
		float radius,
		float range,
		float convergeDistance
	)
	{
		if (shooter.IsProxy)
		{
			Log.Error("Weapon projectiles must be spawned by the shooter's owner.");
			return;
		}

		var bullet = new GameObject(true, "Weapon Projectile");
		var collisionOrigin = position.WithZ(shooter.WorldPosition.z + CollisionHeight);
		bullet.WorldPosition = collisionOrigin;
		bullet.WorldRotation = Rotation.LookAt(direction);
		var projectile = bullet.AddComponent<GameWeaponProjectile>();
		projectile.Shooter = shooter;
		projectile.IsEnemyProjectile = shooter is GameEnemy;
		if (shooter is GamePlayer player)
		{
			var effect = DamageEffectCatalog.Roll(player.ModifierStacks, () => Game.Random.Float());
			projectile.EffectType = effect?.Type ?? GameDamageType.Physical;
			projectile._modifiers = GameShotModifiers.CaptureBullet(player.ModifierStacks, () => Game.Random.Float());
			damage *= projectile._modifiers.CriticalDamageMultiplier;
			projectile._remainingPierces = projectile._modifiers.AdditionalTargets;
			projectile._piercing = projectile._remainingPierces > 0;
		}
		projectile.Direction = direction;
		projectile.Speed = speed;
		projectile.Radius = radius;
		projectile.ShowHitbox = shooter.ShowAttackHitboxes;
		projectile.MuzzleHeight = position.z - collisionOrigin.z;
		projectile.ConvergeDistance = convergeDistance;
		var clearanceOrigin = shooter.WorldPosition + Vector3.Up * CollisionHeight;
		var clearance = projectile.CreateCollisionTrace()
			.Sphere(
				radius: radius,
				from: clearanceOrigin,
				to: collisionOrigin
			)
			.Run();
		if (clearance.Hit || clearance.StartedSolid)
		{
			bullet.WorldPosition = clearance.EndPosition;
		}

		projectile.SpawnPosition = bullet.WorldPosition;

		projectile._damage = damage;
		projectile._remainingRange = range;
		if (!bullet.NetworkSpawn())
		{
			bullet.Destroy();
			Log.Error("Failed to network-spawn weapon projectile.");
		}
	}

	protected override void OnStart()
	{
		var visual = new GameObject(GameObject, true, "Bullet Visual");
		visual.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		if (!IsEnemyProjectile && EffectType == GameDamageType.Plasma)
		{
			PlasmaVisual.AttachBolt(visual);
			_visual = visual;
			UpdateVisualHeight();
			return;
		}

		var renderer = visual.AddComponent<ModelRenderer>();
		if (IsEnemyProjectile)
		{
			// Enemy shots stay round and true to their collision size, so players can read and dodge them.
			renderer.Model = Model.Load("models/dev/sphere.vmdl");
			renderer.Tint = new Color(1f, 0.15f, 0.8f);
			visual.LocalScale = Vector3.One * (Radius * 2f / renderer.Model.Bounds.Size.x);
		}
		else
		{
			// The model is deliberately larger than the collision radius. The tint only colors its tip.
			renderer.Model = Model.Load("models/weapons/mod_bullet.vmdl");
			renderer.Tint = EffectType != GameDamageType.Physical
				? DamageEffectCatalog.Get(EffectType).BulletColor
				: new Color(1f, 0.8f, 0.2f);
		}

		renderer.RenderType = ModelRenderer.ShadowRenderType.Off;
		_visual = visual;
		UpdateVisualHeight();
	}

	private void UpdateVisualHeight()
	{
		if (!_visual.IsValid())
		{
			return;
		}

		var distance = WorldPosition.Distance(SpawnPosition);
		var height = PlayerAim.VisualHeight(
			muzzleHeight: MuzzleHeight,
			distance: distance,
			convergeDistance: ConvergeDistance
		);
		_visual.LocalPosition = Vector3.Up * height;
	}

	protected override void OnUpdate()
	{
		UpdateVisualHeight();
		if (ShowHitbox)
		{
			GameDebugTools.DrawProjectileHitbox(
				projectile: this,
				position: WorldPosition,
				radius: Radius
			);
		}
	}

	protected override void OnFixedUpdate()
	{
		if (IsProxy || _finished)
		{
			return;
		}

		var gameManager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		if ((!Shooter.IsValid() && !IsEnemyProjectile) || (gameManager != null && gameManager.State != GameState.InProgress))
		{
			Finish();
			return;
		}

		var distance = System.MathF.Min(Speed * Time.Delta, _remainingRange);
		var start = WorldPosition;
		var end = start + Direction * distance;
		while (true)
		{
			if (gameManager.IsValid() && gameManager.State != GameState.InProgress)
			{
				Finish();
				return;
			}

			var trace = CreateCollisionTrace().Sphere(
				radius: Radius,
				from: start,
				to: end
			).Run();
			if (!trace.Hit && !trace.StartedSolid)
			{
				break;
			}

			var target = trace.GameObject.IsValid() ? trace.GameObject.GetComponentInParent<GameEntity>() : null;
			var canDamage = target.IsValid() && target.CanTakeDamage && target.Health > 0f
				&& CanDamageTarget(target);
			DrawTravel(
				start: start,
				end: trace.EndPosition,
				color: canDamage ? Color.Green : Color.Red
			);
			var hitEnemy = canDamage && target is GameEnemy;
			var canPierce = hitEnemy && _remainingPierces > 0;
			if (canDamage)
			{
				if (canPierce)
				{
					_hitObjects.Add(target.GameObject);
				}

				ApplyHit(target);
			}

			if (!canPierce)
			{
				Finish();
				return;
			}

			_remainingPierces--;
			start = trace.EndPosition;
		}

		WorldPosition = end;
		_remainingRange -= distance;
		if (ShowHitbox)
		{
			DrawTravel(
				start: start,
				end: end,
				color: Color.Yellow
			);
		}

		if (_remainingRange <= 0f)
		{
			Finish();
		}
	}

	private SceneTrace CreateCollisionTrace()
	{
		var trace = Scene.Trace.IgnoreGameObjectHierarchy(GameObject);
		if (_piercing)
		{
			trace = trace.WithoutTags(GameEntity.EnemyRagdollCollisionTag);
		}
		foreach (var hitObject in _hitObjects)
		{
			if (hitObject.IsValid())
			{
				trace = trace.IgnoreGameObjectHierarchy(hitObject);
			}
		}
		if (IsEnemyProjectile)
		{
			// Apply to both muzzle clearance and travel, including enemies spawned after this shot.
			foreach (var enemy in Scene.GetAllComponents<GameEnemy>())
			{
				trace = trace.IgnoreGameObjectHierarchy(enemy.GameObject);
			}
		}
		else
		{
			// Enemy movement bodies are far slimmer than their models, so player shots also test the enemy hitboxes.
			trace = trace.WithoutTags(GameEntity.PlayerCollisionTag).UseHitboxes();
			trace = trace.WithoutTags(GameEntity.SurvivorCollisionTag);
		}

		return trace;
	}

	private bool CanDamageTarget(GameEntity target)
	{
		if (IsEnemyProjectile)
		{
			return target.CanBeTargetedByEnemies;
		}

		if (Shooter is not GamePlayer)
		{
			return target is GameEnemy;
		}

		return target is GameEnemy or GameSupplyCrate or GameDropship;
	}

	private void ApplyHit(GameEntity target)
	{
		if (Shooter is GamePlayer player)
		{
			var splashDamage = _modifiers.Splash ? _damage * _modifiers.SplashDamageMultiplier : 0f;
			player.ReportBulletHit(
				target: target,
				direction: Direction,
				damage: _damage,
				splashDamage: splashDamage,
				slowDuration: _modifiers.SlowDuration,
				criticalDamageMultiplier: _modifiers.CriticalDamageMultiplier,
				effectType: EffectType
			);
			return;
		}

		target.TakeDamage(
			amount: _damage,
			hitDirection: Direction,
			type: GameDamageType.Physical,
			attacker: Shooter
		);
	}

	private void Finish()
	{
		_finished = true;
		GameObject.Destroy();
	}

	[Rpc.Broadcast(NetFlags.OwnerOnly)]
	private void DrawTravel(
		Vector3 start,
		Vector3 end,
		Color color
	)
	{
		if (!ShowHitbox)
		{
			return;
		}

		GameDebugTools.DrawProjectileTravel(
			projectile: this,
			start: start,
			end: end,
			color: color,
			radius: Radius
		);
	}
}

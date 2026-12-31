using Sandbox;

/// <summary>A stationary host-owned ally. Expiry and destruction never drop rewards or refund a kit.</summary>
public sealed class GameSentry : GameEntity
{
	[Property, Range(1f, 300f), Description("Operational seconds after placement.")] public float LifetimeSeconds { get; set; } = 30f;
	[Property, Range(1f, 2000f)] public float FiringRange { get; set; } = 600f;
	[Property, Range(0.05f, 10f)] public float ShotInterval { get; set; } = 0.25f;
	[Property, Range(1f, 1000f)] public float ShotDamage { get; set; } = 10f;
	[Sync(SyncFlags.FromHost)] public GamePlayer Deployer { get; private set; }
	[Sync(SyncFlags.FromHost)] public TimeSince Age { get; private set; }
	[Sync(SyncFlags.FromHost)] private Rotation AimRotation { get; set; } = Rotation.Identity;
	public override bool CanTakeDamage => Health > 0f;
	public override bool CanBeTargetedByEnemies => CanTakeDamage;
	public override float EnemyTargetRadius => SentryRules.FootprintRadius;
	private GameObject _head;
	private GameObject _barrel;
	private GameEnemy _target;
	private float _nextThink;
	private float _nextShot;

	public static GameSentry Spawn(Vector3 ground, GamePlayer deployer)
	{
		if (!Networking.IsHost || !deployer.IsValid() || !deployer.Active || deployer.IsDead || deployer.IsRoundOver)
		{
			Log.Error("Sentry spawning requires the host and a living active deployer.");
			return null;
		}

		var obj = new GameObject(true, "Sentry Turret");
		obj.WorldPosition = ground;
		obj.Tags.Add(PlayerCollisionTag);
		var collider = obj.AddComponent<BoxCollider>();
		collider.Center = Vector3.Up * 24f;
		collider.Scale = new Vector3(
			x: 40f,
			y: 40f,
			z: 48f
		);
		var sentry = obj.AddComponent<GameSentry>();
		sentry.Deployer = deployer;
		sentry.MaxHealth = 300f;
		sentry.Age = 0f;
		var options = new NetworkSpawnOptions
		{
			OrphanedMode = NetworkOrphaned.Host,
			OwnerTransfer = OwnerTransfer.Fixed,
			AlwaysTransmit = true
		};
		if (!obj.NetworkSpawn(options))
		{
			obj.Destroy();
			Log.Error("Failed to network-spawn sentry; kit must be retained.");
			return null;
		}

		return sentry;
	}

	protected override void OnStart()
	{
		base.OnStart();
		if (!float.IsFinite(LifetimeSeconds) || LifetimeSeconds <= 0f
			|| !float.IsFinite(FiringRange) || FiringRange <= 0f
			|| !float.IsFinite(ShotInterval) || ShotInterval <= 0f
			|| !float.IsFinite(ShotDamage) || ShotDamage <= 0f)
		{
			Log.Error("Sentry lifetime, range, interval and damage must be finite and positive.");
			if (Networking.IsHost)
			{
				GameObject.Destroy();
			}

			return;
		}

		var baseSize = new Vector3(
			x: 40f,
			y: 40f,
			z: 10f
		);
		CreatePart(
			name: "Sentry Base",
			position: Vector3.Up * 5f,
			size: baseSize,
			color: Color.Gray
		);
		var stemSize = new Vector3(
			x: 12f,
			y: 12f,
			z: 24f
		);
		CreatePart(
			name: "Sentry Stem",
			position: Vector3.Up * 20f,
			size: stemSize,
			color: Color.Gray
		);
		var headSize = new Vector3(
			x: 36f,
			y: 24f,
			z: 18f
		);
		_head = CreatePart(
			name: "Sentry Head",
			position: Vector3.Up * GameWeaponProjectile.CollisionHeight,
			size: headSize,
			color: Color.Cyan
		);
		var barrelSize = new Vector3(
			x: 36f,
			y: 8f,
			z: 8f
		);
		_barrel = CreatePart(
			name: "Sentry Barrel",
			position: Vector3.Up * GameWeaponProjectile.CollisionHeight + Vector3.Forward * 24f,
			size: barrelSize,
			color: Color.Gray
		);
	}

	private GameObject CreatePart(
		string name,
		Vector3 position,
		Vector3 size,
		Color color
	)
	{
		var obj = new GameObject(
			parent: GameObject,
			enabled: true,
			name: name
		);
		obj.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		obj.LocalPosition = position;
		obj.LocalScale = size / 50f;
		var renderer = obj.AddComponent<ModelRenderer>();
		renderer.Model = Model.Load("models/dev/box.vmdl");
		renderer.Tint = color;
		return obj;
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if (_head.IsValid())
		{
			_head.WorldRotation = AimRotation;
		}
		if (_barrel.IsValid())
		{
			_barrel.WorldRotation = AimRotation;
			_barrel.WorldPosition = WorldPosition + Vector3.Up * GameWeaponProjectile.CollisionHeight + AimRotation.Forward * 24f;
		}
	}

	protected override void OnFixedUpdate()
	{
		if (!Networking.IsHost || IsProxy)
		{
			return;
		}

		if (!Deployer.IsValid() || !Deployer.Active || !RoundManager.IsValid()
			|| RoundManager.State != GameState.InProgress || Health <= 0f || Age >= LifetimeSeconds)
		{
			GameObject.Destroy();
			return;
		}

		if (Time.Now >= _nextThink)
		{
			_nextThink = Time.Now + 0.25f;
			_target = GameAlliedCombat.FindTarget(this, FiringRange);
		}

		if (!_target.IsValid() || !_target.Active || !_target.CanTakeDamage || _target.Health <= 0f)
		{
			return;
		}

		var offset = _target.WorldPosition - WorldPosition;
		if (offset.LengthSquared <= 1f || offset.LengthSquared > FiringRange * FiringRange)
		{
			return;
		}

		AimRotation = Rotation.LookAt(offset.Normal);
		if (Time.Now < _nextShot || !GameAlliedCombat.HasClearShot(this, _target))
		{
			return;
		}

		_nextShot = Time.Now + ShotInterval;
		var muzzle = WorldPosition + Vector3.Up * GameWeaponProjectile.CollisionHeight;
		GameWeaponProjectile.SpawnAlly(
			shooter: this,
			position: muzzle,
			direction: offset.Normal,
			damage: ShotDamage,
			speed: 1200f,
			radius: 2f,
			range: FiringRange
		);
	}

	protected override void OnHealthDepleted()
	{
		var blast = new GameObject(true, "Sentry Destruction Blast");
		blast.WorldPosition = WorldPosition;
		var settings = new DamageEffectSettings(
			type: GameDamageType.Explosive,
			applicationChance: 1f,
			duration: 0.1f,
			damagePerSecond: 0f,
			maxStacks: 1,
			spreadChance: 0f,
			spreadRadius: 0f,
			instantDamage: DamageEffectCatalog.DefaultExplosionBlastDamage,
			blastRadius: DamageEffectCatalog.DefaultExplosionBlastRadius
		);
		// A neutral blast intentionally hurts players too, unlike a player-owned grenade.
		GameExplosionEffect.Apply(
			origin: blast,
			settings: settings,
			attacker: null,
			destroyOriginAfterExplosion: true
		);
		if (!blast.NetworkSpawn())
		{
			blast.Destroy();
			Log.Error("Failed to network-spawn sentry destruction blast.");
		}

		GameObject.Destroy();
	}
}

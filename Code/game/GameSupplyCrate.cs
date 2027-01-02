using Sandbox;

public enum GameCrateKind
{
	Supply,
	Weapon
}

/// <summary>A 30-health shootable crate with configurable loot from <see cref="GameLootCatalog"/> and 0-3 nearby XP orbs.</summary>
public sealed class GameSupplyCrate : GameEntity
{
	public const int DefaultMinDrops = 1;
	public const int DefaultMaxDrops = 3;

	[Sync(SyncFlags.FromHost)]
	public GameWeaponDefinition Rifle
	{
		get; set;
	}
	[Sync(SyncFlags.FromHost)]
	public GameWeaponDefinition Shotgun
	{
		get; set;
	}
	[Sync(SyncFlags.FromHost)]
	public GameCrateKind Kind
	{
		get; set;
	}
	[Property, Group("Loot"), Description("Minimum items dropped, inclusive. Must be at least one.")] public int MinDrops { get; set; } = DefaultMinDrops;
	[Property, Group("Loot"), Description("Maximum items dropped, inclusive. Must be at least MinDrops.")] public int MaxDrops { get; set; } = DefaultMaxDrops;
	[Sync(SyncFlags.FromHost)] public bool IsLanded { get; private set; } = true;
	[Sync(SyncFlags.FromHost)] private float DeliveryHeight { get; set; }
	[Sync(SyncFlags.FromHost)] private float DescentSpeed { get; set; } = 90f;
	[Sync(SyncFlags.FromHost)] private TimeSince DeliveryClock { get; set; }
	public override bool CanTakeDamage => IsLanded && Health > 0f && !_opened;
	private bool _opened;
	private bool _visualCreated;
	private GameObject _visual;
	private GameObject _parachute;
	private SoundHandle _fallingSound;
	private SoundHandle _landingSound;
	private bool _observedDescent;

	public static GameSupplyCrate Spawn(
		Vector3 groundPosition,
		GameWeaponDefinition rifle,
		GameWeaponDefinition shotgun,
		int minDrops = DefaultMinDrops,
		int maxDrops = DefaultMaxDrops,
		GameCrateKind kind = GameCrateKind.Supply,
		float deliveryHeight = 300f,
		float descentSpeed = 90f
	)
	{
		if (!Networking.IsHost)
		{
			Log.Error("Supply crates must be spawned on the host.");
			return null;
		}

		if (minDrops < 1 || maxDrops < minDrops)
		{
			Log.Error("Supply crates require 1 <= MinDrops <= MaxDrops.");
			return null;
		}

		if (!float.IsFinite(deliveryHeight) || deliveryHeight < 0f
			|| !float.IsFinite(descentSpeed) || descentSpeed <= 0f
			|| !float.IsFinite(groundPosition.x) || !float.IsFinite(groundPosition.y) || !float.IsFinite(groundPosition.z))
		{
			Log.Error("Crate delivery requires finite ground/height and a positive descent speed.");
			return null;
		}

		if (!System.Enum.IsDefined(kind)
			|| (kind == GameCrateKind.Weapon && (rifle == null || shotgun == null || !rifle.Validate() || !shotgun.Validate())))
		{
			Log.Error("Crates require a valid kind; weapon crates also require valid rifle and shotgun resources.");
			return null;
		}

		var name = kind == GameCrateKind.Weapon ? "Weapon Crate" : "Supply Crate";
		var obj = new GameObject(enabled: true, name: name);
		obj.WorldPosition = groundPosition + Vector3.Up * 22f;
		var crate = obj.AddComponent<GameSupplyCrate>();
		crate.MaxHealth = 30f;
		crate.Rifle = rifle;
		crate.Shotgun = shotgun;
		crate.MinDrops = minDrops;
		crate.MaxDrops = maxDrops;
		crate.Kind = kind;
		// Reserve the approved ground location; only local render geometry moves.
		// Sweep the whole delivery envelope upward so roofs cannot be crossed.
		var envelopeMinimum = new Vector3(
			x: -39f,
			y: -39f,
			z: -21f
		);
		var envelopeMaximum = new Vector3(
			x: 39f,
			y: 39f,
			z: 89f
		);
		var envelope = new BBox(mins: envelopeMinimum, maxs: envelopeMaximum);
		var ceiling = obj.Scene.Trace.Box(
			bbox: envelope,
			from: obj.WorldPosition,
			to: obj.WorldPosition + Vector3.Up * deliveryHeight
		).IgnoreGameObjectHierarchy(obj).IgnoreDynamic().Run();
		crate.DeliveryHeight = ceiling.StartedSolid ? 0f : System.MathF.Max(0f, ceiling.EndPosition.z - obj.WorldPosition.z - (ceiling.Hit ? 1f : 0f));
		crate.DescentSpeed = descentSpeed;
		crate.DeliveryClock = 0f;
		crate.IsLanded = crate.DeliveryHeight <= 0f;
		var collider = obj.AddComponent<BoxCollider>();
		collider.Enabled = crate.IsLanded;
		collider.Scale = new Vector3(
			x: 40f,
			y: 40f,
			z: 44f
		);
		if (!obj.NetworkSpawn())
		{
			obj.Destroy();
			Log.Error("Failed to network-spawn supply crate.");
			return null;
		}

		crate.EnsureVisual();
		return crate;
	}

	protected override void OnStart()
	{
		base.OnStart();
		EnsureVisual();
	}

	private void EnsureVisual()
	{
		if (_visualCreated)
		{
			return;
		}

		// OnStart is deferred while paused, but newly spawned crates should already be visible.
		_visual = new GameObject(
			parent: GameObject,
			enabled: true,
			name: "Crate Visual"
		);
		_visual.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		var modelPath = Kind == GameCrateKind.Weapon
			? "models/loot/mod_crate_weapon.vmdl"
			: "models/loot/mod_crate_supply.vmdl";
		var renderer = _visual.AddComponent<ModelRenderer>();
		renderer.Model = Model.Load(modelPath);
		if (!IsLanded)
		{
			_parachute = CrateParachute.Create(parent: _visual);
		}

		_visualCreated = true;
		UpdateDelivery();
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		var manager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		if (manager.IsValid() && manager.State != GameState.InProgress)
		{
			StopDelivery();
			if (Networking.IsHost)
			{
				GameObject.Destroy();
			}
			return;
		}

		EnsureVisual();
		UpdateDelivery();
	}

	private void UpdateDelivery()
	{
		var height = CrateDeliveryMotion.HeightAt(
			height: DeliveryHeight,
			speed: DescentSpeed,
			age: DeliveryClock
		);
		if (Networking.IsHost && !IsLanded && height <= 0f)
		{
			IsLanded = true;
		}

		var collider = GetComponent<BoxCollider>(includeDisabled: true);
		if (collider.IsValid())
		{
			collider.Enabled = IsLanded;
		}
		_visual.LocalPosition = Vector3.Up * (IsLanded ? 0f : height);
		if (_parachute.IsValid())
		{
			CrateParachute.Update(_parachute);
		}
		if (!IsLanded)
		{
			_observedDescent = true;
			// Only unusually long deliveries need to replay the sustained sample.
			if (_fallingSound == null || !_fallingSound.IsPlaying)
			{
				_fallingSound = Sound.Play(GameSounds.CrateFall, _visual.WorldPosition);
			}
			_fallingSound.Position = _visual.WorldPosition;
			return;
		}

		if (_observedDescent)
		{
			_observedDescent = false;
			StopDelivery();
			_landingSound = Sound.Play(GameSounds.CrateLand, WorldPosition);
		}
	}

	private void StopDelivery()
	{
		_fallingSound?.Stop();
		_landingSound?.Stop();
		if (_parachute.IsValid())
		{
			_parachute.Destroy();
		}
	}

	protected override void OnDisabled()
	{
		base.OnDisabled();
		StopDelivery();
		_observedDescent = false;
		if (_visual.IsValid())
		{
			_visual.Destroy();
		}
		_visualCreated = false;
	}

	private LootDefinition RollLoot()
	{
		if (Kind == GameCrateKind.Weapon)
		{
			return GameLootCatalog.RollWeapon(random: () => Game.Random.Float());
		}

		var spawner = Scene.GetAllComponents<GameCrateSpawner>().FirstOrDefault();
		var flareChance = spawner?.GetFlareDropChance() ?? 0f;
		return GameLootCatalog.Roll(flareChance: flareChance, random: () => Game.Random.Float());
	}

	protected override void OnHealthDamaged(Vector3 hitDirection, bool isKill)
	{
		if (!isKill)
		{
			GameSounds.Broadcast(path: GameSounds.CrateHit, position: WorldPosition);
		}
	}

	protected override void OnHealthDepleted()
	{
		if (_opened || !IsLanded)
		{
			return;
		}

		if (MinDrops < 1 || MaxDrops < MinDrops)
		{
			Log.Error("Supply crates require 1 <= MinDrops <= MaxDrops.");
			return;
		}

		_opened = true;
		GameSounds.Broadcast(path: GameSounds.CrateBreak, position: WorldPosition);
		var dropCount = Game.Random.Int(MinDrops, MaxDrops);
		var groundPosition = WorldPosition - Vector3.Up * 22f;
		for (var i = 0; i < dropCount; i++)
		{
			var definition = RollLoot();
			var weapon = definition.WeaponSlot switch
			{
				LootWeaponSlot.Rifle => Rifle,
				LootWeaponSlot.Shotgun => Shotgun,
				_ => null
			};
			// Spread multiple pickups evenly around a 32-unit ring; keep a single pickup centered.
			var angle = i * System.MathF.PI * 2f / dropCount;
			var offset = Vector3.Zero;
			if (dropCount > 1)
			{
				var directionX = System.MathF.Cos(angle);
				var directionY = System.MathF.Sin(angle);
				var direction = new Vector3(
					directionX,
					directionY,
					0f
				);
				offset = direction * 32f;
			}
			var pickupPosition = groundPosition + offset;
			GameLootPickup.Spawn(
				groundPosition: pickupPosition,
				definition: definition,
				weapon: weapon
			);
		}

		var orbCount = Game.Random.Int(0, 3);
		for (var i = 0; i < orbCount; i++)
		{
			var angle = Game.Random.Float(0f, System.MathF.PI * 2f);
			var distance = Game.Random.Float(24f, 48f);
			var directionX = System.MathF.Cos(angle);
			var directionY = System.MathF.Sin(angle);
			var direction = new Vector3(
				directionX,
				directionY,
				0f
			);
			var orbPosition = groundPosition + direction * distance;
			GameExperienceOrb.Spawn(
				scene: Scene,
				position: orbPosition,
				amount: 1
			);
		}

		GameObject.Destroy();
	}
}

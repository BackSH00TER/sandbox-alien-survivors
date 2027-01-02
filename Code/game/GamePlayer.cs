using Sandbox;

public sealed class GamePlayer : GameEntity, ILootCollector, IModifierRecipient, IGameArmedPawn
{
	[Property, RequireComponent]
	public PlayerController Controller
	{
		get; set;
	}
	[Property, RequireComponent]
	public GamePlayerStats Stats
	{
		get; set;
	}
	[Property, Range(0.25f, 4f)] public float Zoom { get; set; } = 1.5f;
	[Property, Group("Spectate"), Range(0f, 2000f), Description("Height above the death position that the UAV flies at.")] public float UavAltitude { get; set; } = 600f;
	[Property, Group("Spectate"), Range(100f, 3000f)] public float UavSpeed { get; set; } = 900f;
	[Property, Group("Spectate"), Description("Camera offset from the UAV. Higher and steeper than the alive camera.")] public Vector3 UavCameraOffset { get; set; } = new Vector3(-350f, 0f, 800f);
	[Property, Group("Armor"), Range(1, 1000), Description("Most armor a player can build up from pickups. At the cap, armor stays on the ground for teammates.")] public int MaxArmor { get; set; } = 50;
	[Property, Group("Force Field"), Range(1, 10), Sync(SyncFlags.FromHost)] public int ForceFieldCapacity { get; set; } = 3;
	[Property, Group("Force Field"), Range(0.1f, 60f), Sync(SyncFlags.FromHost)] public float ForceFieldRechargeSeconds { get; set; } = 8f;
	[Sync(SyncFlags.FromHost)] public int ForceFieldHits { get; private set; }
	[Sync(SyncFlags.FromHost)] public float ForceFieldRechargeRemaining { get; private set; }
	public bool HasForceField => ModifierStacks(GameModifier.ForceField) > 0;
	public bool ForceFieldVisible => Active && !IsDead && !IsRoundOver && HasForceField && ForceFieldHits > 0;
	[Property, Group("Revive"), Range(0.05f, 1f), Description("Fraction of max health a revived player comes back with.")] public float ReviveHealthFraction { get; set; } = 0.5f;
	[Property, Group("Revive"), Range(0f, 10f), Description("Seconds a revived player cannot take damage.")] public float ReviveInvulnerableSeconds { get; set; } = 3f;
	[Property, Group("Weapon"), Description("Weapon equipped on spawn. If unassigned, uses weapons/pistol.weapon.")]
	public GameWeaponDefinition StartingWeapon
	{
		get; set;
	}
	[Property, Group("Weapon"), Range(90f, 1440f), Description("Fastest the right stick can turn the aim, in degrees per second. Lower is less sensitive.")] public float ControllerAimSpeed { get; set; } = 900f;
	[Property, Group("Weapon"), Range(0f, 1f), Description("How strongly controller aim leans toward enemies near it. Zero turns aim assist off.")] public float ControllerAimAssist { get; set; } = 0.75f;
	[Property, Group("Weapon"), Range(0.01f, 5f), Description("Width of the red aiming laser in world units.")] public float LaserWidth { get; set; } = 0.25f;
	[Sync(SyncFlags.FromHost)]
	public GameWeaponDefinition EquippedWeapon
	{
		get; private set;
	}
	[Property, Group("Debug")] public bool ShowAttackDebug { get; set; } = true;

	[Group("Experience")][Property, Range(1, 1000)] public int BaseExperienceToLevel { get; set; } = 3;
	[Group("Experience")][Property, Range(0, 1000)] public int ExperienceGrowthPerLevel { get; set; } = 2;

	[Sync(SyncFlags.FromHost)] public int Level { get; private set; } = 1;
	[Sync(SyncFlags.FromHost)]
	public int Experience
	{
		get; private set;
	}
	public int ExperienceToNextLevel => System.Math.Max(1, BaseExperienceToLevel + ExperienceGrowthPerLevel * (Level - 1));

	[Sync(SyncFlags.FromHost)]
	public int PendingModifierChoices
	{
		get; private set;
	}
	[Sync(SyncFlags.FromHost)]
	public int RerollDice
	{
		get; private set;
	}
	[Sync(SyncFlags.FromHost)] public int FragGrenades { get; private set; }
	[Sync(SyncFlags.FromHost)] public int StickyGrenades { get; private set; }

	public bool CanRerollModifiers => Active && !IsDead && !IsRoundOver && PendingModifierChoices > 0 && RerollDice > 0
		&& ModifierCatalog.HasAlternativeOffer(ModifierStacks, CurrentModifierOffer());

	private GameModifier[] CurrentModifierOffer()
	{
		return ModifierOptions.ToArray();
	}

	public bool AddRerollDice(int amount)
	{
		if (!Networking.IsHost || amount <= 0 || amount > int.MaxValue - RerollDice)
		{
			Log.Error("Reroll dice require the host, a positive amount and space in the counter.");
			return false;
		}
		if (!Active || IsDead || IsRoundOver)
		{
			return false;
		}

		RerollDice += amount;
		return true;
	}

	private const float PickupTextHeight = 125f;
	private const float PickupTextSpacing = 26f;
	private readonly List<GameFloatingText> _pickupTexts = new();

	/// <summary>Tells the player who collected an item what it gave them. Only they see it.</summary>
	[Rpc.Owner]
	public void ShowPickupText(LootKind kind, float gained)
	{
		_pickupTexts.RemoveAll(existing => !existing.IsValid());
		// Items often arrive together, so each new line starts above the ones still rising.
		var height = PickupTextHeight;
		foreach (var existing in _pickupTexts)
		{
			height = System.MathF.Max(height, existing.Height + PickupTextSpacing);
		}

		var definition = GameLootCatalog.Get(kind);
		var text = GameLootCatalog.PopupText(definition: definition, gained: gained);
		var pickupText = GameFloatingText.SpawnAbove(
			target: GameObject,
			offset: Vector3.Up * height,
			text: text,
			color: definition.PopupColor
		);
		_pickupTexts.Add(pickupText);
	}

	public int GrenadeCount(GrenadeKind kind)
	{
		return kind == GrenadeKind.Sticky ? StickyGrenades : FragGrenades;
	}

	private void SetGrenadeCount(GrenadeKind kind, int count)
	{
		if (kind == GrenadeKind.Sticky)
		{
			StickyGrenades = count;
		}
		else
		{
			FragGrenades = count;
		}
	}

	/// <summary>Host only. Adds grenades up to the carry limit.</summary>
	public bool AddGrenades(GrenadeKind kind, int amount)
	{
		if (!Networking.IsHost || amount <= 0)
		{
			Log.Error("Grenades require the host and a positive amount.");
			return false;
		}

		var count = GrenadeCount(kind);
		var maximum = GameGrenadeCatalog.Get(kind).MaxCarried;
		if (!Active || IsDead || IsRoundOver || count >= maximum)
		{
			return false;
		}

		var newCount = System.Math.Min(maximum, count + amount);
		SetGrenadeCount(kind: kind, count: newCount);
		return true;
	}

	[Sync(SyncFlags.FromHost)]
	public int ModifierOfferId
	{
		get; private set;
	}
	[Sync(SyncFlags.FromHost)]
	public NetList<GameModifier> ModifierOptions { get; private set; } = new();
	[Sync(SyncFlags.FromHost)]
	public int AttackSpeedStacks
	{
		get; private set;
	}
	[Sync(SyncFlags.FromHost)]
	public int VitalityStacks
	{
		get; private set;
	}
	[Sync(SyncFlags.FromHost)] private NetDictionary<GameModifier, int> EffectModifierStacks { get; set; } = new();

	public int ModifierStacks(GameModifier modifier) => modifier switch
	{
		GameModifier.AttackSpeed => AttackSpeedStacks,
		GameModifier.Vitality => VitalityStacks,
		_ => EffectModifierStacks.TryGetValue(modifier, out var count) ? count : 0
	};

	/// <summary>Lets the inventory UI detect changed upgrade counts without depending on dictionary iteration order.</summary>
	public int ModifierContentHash()
	{
		int hash = System.HashCode.Combine(AttackSpeedStacks, VitalityStacks);
		foreach (var pair in EffectModifierStacks)
		{
			hash ^= System.HashCode.Combine(pair.Key, pair.Value);
		}

		return hash;
	}

	public float EffectiveAttackInterval => EquippedWeapon == null ? 0f
		: System.MathF.Max(MinimumAttackInterval, 1f / (EquippedWeapon.FireRate * ModifierCatalog.AttackRateMultiplier(ModifierStacks)));
	/// <summary>Current values that upgrade cards compare against.</summary>
	public ModifierStatSources ModifierStatSources => new(
		MaxHealth: MaxHealth,
		WeaponDamage: EquippedWeapon?.Damage,
		WeaponFireRate: EquippedWeapon?.FireRate,
		MinimumAttackInterval: MinimumAttackInterval,
		ForceFieldCapacity: ForceFieldCapacity,
		ForceFieldRechargeSeconds: ForceFieldRechargeSeconds
	);
	public float EffectiveAttackRange => EquippedWeapon?.Range ?? 0f;
	public float CritChance => GameShotModifiers.CritChance(ModifierStacks);
	public float CritDamage => GameShotModifiers.CritDamage(ModifierStacks);
	public float ExperienceCollectionRangeMultiplier => ModifierCatalog.ExperienceCollectionRangeMultiplier(ModifierStacks);

	float ILootCollector.HealthPickupMultiplier => 1f + ModifierCatalog.Bonus(GameModifier.HealthPickupBonus, ModifierStacks);
	float ILootCollector.ArmorPickupMultiplier => 1f + ModifierCatalog.Bonus(GameModifier.ArmorPickupBonus, ModifierStacks);
	bool ILootCollector.CanReceiveHealthPickup => Active && !IsDead && !IsRoundOver
		&& (Health < MaxHealth || HealingSurvivors().Any(survivor => survivor.Health < survivor.MaxHealth));
	float ILootCollector.HealthPickupTotal => Health + HealingSurvivors().Sum(survivor => survivor.Health);
	bool ILootCollector.HasSentryKit => GetComponent<GameSentryDeployment>()?.HasKit == true;

	private readonly List<GameSurvivor> _healingSurvivors = new();
	private float _nextHealingSurvivorSearch;

	internal void InvalidateHealthPickupSurvivors()
	{
		_nextHealingSurvivorSearch = 0f;
	}

	private IEnumerable<GameSurvivor> HealingSurvivors()
	{
		if (Time.Now >= _nextHealingSurvivorSearch)
		{
			_nextHealingSurvivorSearch = Time.Now + 0.25f;
			_healingSurvivors.Clear();
			_healingSurvivors.AddRange(Scene.GetAllComponents<GameSurvivor>());
		}

		var steamId = GameObject.Network.Owner?.SteamId ?? 0UL;
		if (steamId == 0)
		{
			yield break;
		}

		foreach (var survivor in _healingSurvivors)
		{
			if (survivor.IsValid() && survivor.Active && !survivor.IsDead
				&& survivor.Scene == Scene && survivor.LeaderSteamId == steamId)
			{
				yield return survivor;
			}
		}
	}

	bool ILootCollector.RestoreHealthFromPickup(float amount)
	{
		if (!Networking.IsHost || !this.IsValid() || !Active
			|| !float.IsFinite(amount) || amount <= 0f || IsDead || IsRoundOver)
		{
			Log.Warning("Shared health pickups require a living player, active round and positive finite healing on the host.");
			return false;
		}

		var healed = RestoreHealth(amount);
		foreach (var survivor in HealingSurvivors())
		{
			var survivorHealed = survivor.RestoreHealth(amount);
			healed |= survivorHealed;
		}

		return healed;
	}

	bool ILootCollector.AddSentryKit()
	{
		if (!Networking.IsHost)
		{
			Log.Error("Sentry kits must be granted on the host.");
			return false;
		}

		var deployment = GameObject.GetOrAddComponent<GameSentryDeployment>();
		return deployment.AddKit();
	}

	public bool IsDead => Health <= 0f;
	public bool IsInExtractionTransport => RoundManager.IsValid() && RoundManager.Extraction.IsValid()
		&& RoundManager.Extraction.IsBoarded(this);
	public override bool CanBeTargetedByEnemies => !IsDead && !IsInExtractionTransport;
	public override float EnemyTargetRadius => Controller.BodyRadius;

	bool ILootCollector.HasDeadTeammate => Scene.GetAllComponents<GamePlayer>().Any(player => player.IsDead);

	bool ILootCollector.FireReviveFlare()
	{
		var flare = GameReviveFlare.Spawn(WorldPosition);
		return flare.IsValid();
	}

	public bool IsRoundOver
	{
		get
		{
			return (Stats.IsValid() && Stats.IsRoundOver)
				|| (RoundManager.IsValid() && RoundManager.State == GameState.Ended);
		}
	}
	// Dead, god mode and the post-revive grace period all block damage.
	public override bool CanTakeDamage => !IsDead && !IsInExtractionTransport && !GodMode && Time.Now >= _invulnerableUntil;

	/// <summary>Debug only: while true this player takes no damage.</summary>
	[Sync(SyncFlags.FromHost)]
	public bool GodMode
	{
		get; internal set;
	}

	/// <summary>
	/// Missing health that is not shown as blood. Set on revive so a revived player comes back clean, then
	/// shrinks as they heal so blood only appears from damage taken after that.
	/// </summary>
	[Sync(SyncFlags.FromHost)]
	public float BloodOffset
	{
		get; private set;
	}

	// A dead player shows no blood, so the UAV drone and the body on revive are clean.
	public override float BloodAmount => IsDead ? 0f : System.MathF.Max(0f, base.BloodAmount - BloodOffset);

	/// <summary>Host only: when this player died, used to raise the flare drop chance the longer they stay dead.</summary>
	public float DeathTime
	{
		get; private set;
	}

	[Sync(SyncFlags.FromHost)]
	private float StunEndTime
	{
		get; set;
	}
	public bool IsStunned => Time.Now < StunEndTime;

	private static readonly Vector3 BaseCameraOffset = new Vector3(
		x: -750f,
		y: 0f,
		z: 1200f
	);
	// Low enough that a fully upgraded rifle still benefits from every attack rate pick.
	private const float MinimumAttackInterval = 0.05f;
	// Keeps a shot from dropping steeply when the cursor is right at the muzzle.
	private const float MinimumConvergeDistance = 40f;
	private const float StickAimDistance = 300f;
	private const float GrenadeAimRadius = 16f;
	private bool _missingCameraLogged;
	private bool _wasDead;
	private int _heardLevel;
	private int _heardExperience;
	private float _invulnerableUntil; // host clock, only the host checks it
	private float _baseWalkSpeed;
	private int _shotsSincePowerShot;
	// Only the owner aims and fires, so shots leave on the frame they see instead of after a trip to the host.
	private float _nextAttackTime;
	private GameWeaponDefinition _attackWeapon;
	// Lands the current melee swing when the weapon visibly reaches the aim.
	private System.Action _pendingSwing;
	private float _swingContactTime;
	private Vector3 _aimPoint;
	private bool _hasAim;
	private GameStickAim _stickAim;
	private float _nextThrowRequestTime;
	private float _nextGrenadeTime; // host clock, only the host checks it

	protected override void OnStart()
	{
		base.OnStart();
		var playerRigidbody = Controller.Body;
		if (!AddCollisionTag(playerRigidbody, PlayerCollisionTag))
		{
			Log.Error("Game player requires physics shapes to assign its collision tag.");
		}
		if (Networking.IsHost)
		{
			GameObject.GetOrAddComponent<GameSentryDeployment>();
		}

		var heldWeapon = GameObject.GetOrAddComponent<GamePlayerHeldWeaponModel>();
		heldWeapon.Flags |= ComponentFlags.NotNetworked | ComponentFlags.NotSaved;
		var uavVisual = GameObject.GetOrAddComponent<GameUavVisual>();
		uavVisual.Flags |= ComponentFlags.NotNetworked | ComponentFlags.NotSaved;
		var forceFieldVisual = GameObject.GetOrAddComponent<GameForceFieldVisual>();
		forceFieldVisual.Flags |= ComponentFlags.NotNetworked | ComponentFlags.NotSaved;
		Controller.UseCameraControls = false;
		Controller.UseLookControls = false;
		Controller.UseInputControls = false;
		Controller.RunByDefault = false;
		Controller.AltMoveButton = "";
		Controller.RunSpeed = Controller.WalkSpeed;
		_baseWalkSpeed = Controller.WalkSpeed;
		_heardLevel = Level;
		_heardExperience = Experience;

		if (Networking.IsHost && !TryRestoreProgress())
		{
			EquipWeapon(StartingWeapon ?? ResourceLibrary.Get<GameWeaponDefinition>("weapons/pistol.weapon"));
			QueueModifierChoice();
		}
	}

	/// <summary>Every peer keeps the record, since a client only learns it is the next host around when this runs.</summary>
	protected override void OnDestroy()
	{
		base.OnDestroy();
		var steamId = Stats?.OwnerSteamId ?? 0;
		if (steamId == 0 || !RoundManager.IsValid() || !RoundManager.TimelineReady)
		{
			return;
		}

		RoundManager.Round.DepartedPlayers[steamId] = new GamePlayerRecord
		{
			Weapon = EquippedWeapon,
			MaxHealth = MaxHealth,
			Health = Health,
			Armor = Armor,
			BloodOffset = BloodOffset,
			Level = Level,
			Experience = Experience,
			RerollDice = RerollDice,
			FragGrenades = FragGrenades,
			StickyGrenades = StickyGrenades,
			PendingModifierChoices = PendingModifierChoices,
			ModifierOptions = ModifierOptions.ToList(),
			AttackSpeedStacks = AttackSpeedStacks,
			VitalityStacks = VitalityStacks,
			ForceFieldHits = ForceFieldHits,
			ForceFieldRechargeRemaining = ForceFieldRechargeRemaining,
			ForceFieldCapacity = ForceFieldCapacity,
			ForceFieldRechargeSeconds = ForceFieldRechargeSeconds,
			EffectModifierStacks = EffectModifierStacks.ToDictionary(pair => pair.Key, pair => pair.Value)
		};
	}

	/// <summary>Host only. Gives a player who rejoins the round what they had when they left.</summary>
	private bool TryRestoreProgress()
	{
		var owner = GameObject.Network.Owner;
		if (owner == null || !RoundManager.IsValid() || !RoundManager.TimelineReady)
		{
			return false;
		}

		// A record without a weapon was taken before the host had set the player up, so start them normally.
		if (!RoundManager.Round.DepartedPlayers.Remove(owner.SteamId, out var record) || record.Weapon == null)
		{
			return false;
		}

		AttackSpeedStacks = record.AttackSpeedStacks;
		VitalityStacks = record.VitalityStacks;
		foreach (var stacks in record.EffectModifierStacks)
		{
			EffectModifierStacks[stacks.Key] = stacks.Value;
		}

		Level = record.Level;
		Experience = record.Experience;
		RerollDice = record.RerollDice;
		FragGrenades = record.FragGrenades;
		StickyGrenades = record.StickyGrenades;
		PendingModifierChoices = record.PendingModifierChoices;
		ModifierOptions.AddRange(record.ModifierOptions);
		ModifierOfferId++;
		RestoreVitals(
			maxHealth: record.MaxHealth,
			health: record.Health,
			armor: record.Armor
		);
		BloodOffset = record.BloodOffset;
		ForceFieldCapacity = record.ForceFieldCapacity;
		ForceFieldRechargeSeconds = record.ForceFieldRechargeSeconds;
		SetForceFieldState(new ForceFieldState(record.ForceFieldHits, record.ForceFieldRechargeRemaining));
		if (IsDead)
		{
			DeathTime = Time.Now;
		}

		EquipWeapon(record.Weapon);
		return true;
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		UpdateDeadState();
		UpdateExtractionBoarding();
		UpdateForceField();
		if (IsProxy)
		{
			return;
		}

		PlayProgressSounds();
		ControllerInput.Update();
		Mouse.CursorType = IsRoundOver || GamePauseMenu.IsOpen ? "default" : "none";
		var hadAim = _hasAim;
		_hasAim = false;
		if (IsRoundOver)
		{
			return;
		}

		if (IsDead)
		{
			_pendingSwing = null;
			UpdateUav();
			return;
		}

		var deployment = GetComponent<GameSentryDeployment>();
		if (deployment.IsValid() && !IsInExtractionTransport)
		{
			deployment.UpdateInput();
		}
		if (deployment?.IsPlacing != true && !GamePauseMenu.IsOpen)
		{
			var extraction = RoundManager.IsValid() ? RoundManager.Extraction : null;
			var extractionInteraction = extraction.IsValid() && extraction.CanInteract(this);
			var usePressed = Input.Pressed("Use");
			var survivor = usePressed && !IsInExtractionTransport ? GameSurvivor.FindNearestRescue(this) : null;
			if (survivor.IsValid())
			{
				RescueSurvivor(survivor);
			}
			else if (extractionInteraction && Input.Down("Use"))
			{
				if (usePressed || Time.Now >= _nextExtractionUse)
				{
					_nextExtractionUse = Time.Now + 0.15f;
					UseExtractionObjective(expectedPhase: extraction.Phase, pressed: usePressed);
				}
			}
			else if (usePressed)
			{
				var pickup = GameLootPickup.FindNearestWeapon(this);
				if (pickup.IsValid())
				{
					PickupWeapon(pickup);
				}
			}
		}

		if (ShowAttackDebug)
		{
			GameDebugTools.DrawAttackRange(this);
		}

		var camera = Scene.Camera;
		if (!camera.IsValid())
		{
			if (!_missingCameraLogged)
			{
				Log.Error("GamePlayer requires an active scene camera.");
				_missingCameraLogged = true;
			}

			return;
		}

		_missingCameraLogged = false;
		camera.WorldPosition = WorldPosition + BaseCameraOffset / Zoom.Clamp(0.25f, 4f);
		camera.WorldRotation = Rotation.LookAt(-BaseCameraOffset, Vector3.Up);

		if (IsInExtractionTransport)
		{
			_pendingSwing = null;
			return;
		}

		if (GamePauseMenu.IsOpen)
		{
			// With other players the round goes on behind the menu, so keep firing in the same direction.
			_hasAim = hadAim;
			UpdateAttack();
			return;
		}

		UpdateAim(camera);
		UpdateAttack();
		UpdateGrenades();
	}

	private float _nextExtractionUse;
	private bool _boardingApplied;

	private void UpdateExtractionBoarding()
	{
		var boarded = IsInExtractionTransport;
		if (boarded != _boardingApplied)
		{
			_boardingApplied = boarded;
			Controller.Enabled = !boarded && !IsDead;
			Controller.ColliderObject.Enabled = !boarded;
			Controller.Body.MotionEnabled = !boarded && !IsDead;
		}

		if (boarded)
		{
			Controller.WishVelocity = Vector3.Zero;
			Controller.Body.Velocity = Vector3.Zero;
			WorldPosition = RoundManager.Extraction.PlayerCabinPosition(this);
		}
	}

	[Rpc.Host(NetFlags.OwnerOnly)]
	private void UseExtractionObjective(ExtractionPhase expectedPhase, bool pressed)
	{
		var extraction = RoundManager.IsValid() ? RoundManager.Extraction : null;
		// A delayed repair press must never become an unintended pickup call or boarding toggle.
		if (!extraction.IsValid() || extraction.Phase != expectedPhase)
		{
			return;
		}

		extraction.Interact(player: this, pressed: pressed);
	}

	private void UpdateAim(CameraComponent camera)
	{
		// Aim on the plane bullets travel along.
		Vector3 aimPoint;
		if (ControllerInput.IsActive)
		{
			aimPoint = GetStickAimPoint();
		}
		else
		{
			// Coming back to the controller starts from wherever the cursor left the aim.
			_stickAim?.Reset();
			if (!TryGetCursorAimPoint(camera, out aimPoint))
			{
				return;
			}
		}

		var muzzleOffset = Vector3.Zero;
		var heldWeapon = GetComponent<GamePlayerHeldWeaponModel>();
		if (heldWeapon.IsValid() && heldWeapon.TryGetMuzzlePosition(out var muzzlePosition))
		{
			var currentAim = Rotation.FromYaw(Controller.EyeAngles.yaw);
			muzzleOffset = currentAim.Inverse * (muzzlePosition - WorldPosition);
		}

		var hasYaw = PlayerAim.TryGetYaw(
			targetOffset: aimPoint - WorldPosition,
			muzzleOffset: muzzleOffset,
			yaw: out var yaw
		);
		if (!hasYaw)
		{
			return;
		}

		_aimPoint = aimPoint;
		_hasAim = true;
		// Character locomotion uses the cursor direction to rotate the upper body
		// independently from the legs while the player is moving.
		var aimRotation = Rotation.FromYaw(yaw);
		Controller.EyeAngles = aimRotation.Angles();
	}

	private bool TryGetCursorAimPoint(CameraComponent camera, out Vector3 aimPoint)
	{
		var ray = camera.ScreenPixelToRay(Mouse.Position);
		var aimHeight = WorldPosition.z + GameWeaponProjectile.CollisionHeight;
		return PlayerAim.TryGetPoint(
			rayOrigin: ray.Position,
			rayDirection: ray.Forward,
			height: aimHeight,
			point: out aimPoint
		);
	}

	private Vector3 GetStickAimPoint()
	{
		var cameraRotation = Rotation.LookAt(-BaseCameraOffset, Vector3.Up);
		var cameraYaw = cameraRotation.Angles().yaw;
		var freeDistance = System.MathF.Min(StickAimDistance, EffectiveAttackRange);
		_stickAim ??= new GameStickAim(this);
		return _stickAim.Update(cameraYaw: cameraYaw, freeDistance: freeDistance);
	}

	/// <summary>Owner only. Gets where the controller reticle belongs: on the enemy the laser hits, otherwise out along the aim.</summary>
	public bool TryGetStickReticle(out Vector3 position)
	{
		position = _aimPoint;
		if (EquippedWeapon == null)
		{
			return false;
		}

		var hasShot = TryGetShotTransform(
			origin: out var origin,
			forward: out var forward,
			aimDistance: out _
		);
		if (!hasShot)
		{
			return false;
		}

		// Matches the path and filters of a player's bullet, so the reticle marks what the next shot would hit.
		var start = origin.WithZ(WorldPosition.z + GameWeaponProjectile.CollisionHeight);
		var trace = Scene.Trace.Sphere(
			radius: EquippedWeapon.ProjectileRadius,
			from: start,
			to: start + forward * EffectiveAttackRange
		).WithoutTags(PlayerCollisionTag).UseHitboxes().Run();
		var enemy = trace.GameObject.IsValid() ? trace.GameObject.GetComponentInParent<GameEnemy>() : null;
		if (enemy.IsValid() && enemy.CanTakeDamage && enemy.Health > 0f)
		{
			var bodyHeight = enemy.Controller.IsValid() ? enemy.Controller.BodyHeight : 72f;
			position = enemy.WorldPosition + Vector3.Up * bodyHeight * enemy.WorldScale.z * 0.5f;
		}

		return true;
	}

	private void UpdateAttack()
	{
		if (EquippedWeapon == null || GetComponent<GameSentryDeployment>()?.IsPlacing == true)
		{
			_attackWeapon = null;
			_pendingSwing = null;
			return;
		}

		var readyTime = Time.Now + EffectiveAttackInterval;
		if (_attackWeapon != EquippedWeapon)
		{
			_attackWeapon = EquippedWeapon;
			_pendingSwing = null;
			_nextAttackTime = readyTime;
		}

		// Attack speed upgrades also shorten a cooldown that is already running.
		_nextAttackTime = System.MathF.Min(_nextAttackTime, readyTime);
		var gameManager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		if (gameManager != null && gameManager.State != GameState.InProgress)
		{
			_pendingSwing = null;
			return;
		}

		// Checked before the next attack, so a sudden attack speed upgrade cannot skip a swing's hits.
		var isAttackReady = Time.Now >= _nextAttackTime;
		if (_pendingSwing != null && (isAttackReady || Time.Now >= _swingContactTime))
		{
			var landSwing = _pendingSwing;
			_pendingSwing = null;
			landSwing();
		}

		if (!isAttackReady)
		{
			return;
		}

		_nextAttackTime = readyTime;
		FireWeapon();
	}

	private void UpdateGrenades()
	{
		if (!_hasAim || Time.Now < _nextThrowRequestTime)
		{
			return;
		}

		foreach (var grenade in GameGrenadeCatalog.All)
		{
			if (!Input.Pressed(grenade.ThrowAction) || GrenadeCount(grenade.Id) <= 0)
			{
				continue;
			}

			_nextThrowRequestTime = Time.Now + GameGrenadeCatalog.ThrowCooldownSeconds;
			var target = GetGrenadeTarget();
			ThrowGrenade(kind: grenade.Id, target: target);
			return;
		}
	}

	/// <summary>The ground below the cursor or, with a controller, at the first enemy along the aim.</summary>
	private Vector3 GetGrenadeTarget()
	{
		if (!ControllerInput.IsActive)
		{
			// The aim point is at bullet height, so the grenade lands on the ground below it.
			return _aimPoint.WithZ(WorldPosition.z);
		}

		// The stick only aims as far as the weapon reaches, which is too short for a throw with a melee weapon.
		var forward = Rotation.FromYaw(Controller.EyeAngles.yaw).Forward;
		var start = WorldPosition + Vector3.Up * GameWeaponProjectile.CollisionHeight;
		var trace = Scene.Trace.Sphere(
			radius: GrenadeAimRadius,
			from: start,
			to: start + forward * GrenadeFlight.MaxThrowDistance
		).WithoutTags(PlayerCollisionTag, EnemyRagdollCollisionTag).UseHitboxes().Run();
		var enemy = trace.GameObject.IsValid() ? trace.GameObject.GetComponentInParent<GameEnemy>() : null;
		return enemy.IsValid() ? enemy.WorldPosition : WorldPosition + forward * StickAimDistance;
	}

	[Rpc.Host(NetFlags.OwnerOnly)]
	private void ThrowGrenade(GrenadeKind kind, Vector3 target)
	{
		if (!System.Enum.IsDefined(kind) || target.IsNaN || target.IsInfinity)
		{
			Log.Warning("Rejected an invalid grenade throw.");
			return;
		}

		var gameManager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		var count = GrenadeCount(kind);
		if (!Active || IsDead || count <= 0 || Time.Now < _nextGrenadeTime
			|| (gameManager != null && gameManager.State != GameState.InProgress))
		{
			return;
		}

		var thrown = GameGrenade.Throw(
			thrower: this,
			kind: kind,
			target: target
		);
		if (!thrown)
		{
			return;
		}

		// A little shorter than the owner's cooldown, so uneven latency does not drop a throw.
		_nextGrenadeTime = Time.Now + GameGrenadeCatalog.ThrowCooldownSeconds * 0.5f;
		SetGrenadeCount(kind: kind, count: count - 1);
	}

	protected override void OnFixedUpdate()
	{
		var moveSpeedBonus = ModifierCatalog.Bonus(GameModifier.MoveSpeed, ModifierStacks);
		Controller.WalkSpeed = _baseWalkSpeed * (1f + moveSpeedBonus);
		Controller.RunSpeed = Controller.WalkSpeed;
		if (IsStunned || IsRoundOver || IsInExtractionTransport)
		{
			StopMovement();
		}
		else if (!IsProxy && !IsDead)
		{
			var cameraRotation = Rotation.LookAt(-BaseCameraOffset, Vector3.Up);
			var movementRotation = Rotation.FromYaw(cameraRotation.Angles().yaw);
			var moveInput = GamePauseMenu.IsOpen ? Vector3.Zero : Input.AnalogMove;
			Controller.WishVelocity = Controller.Mode.UpdateMove(movementRotation, moveInput);
		}

		if (!Networking.IsHost)
		{
			return;
		}

		if (BloodOffset > base.BloodAmount)
		{
			BloodOffset = base.BloodAmount;
		}

		var gameManager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		if (gameManager != null && gameManager.State != GameState.InProgress)
		{
			return;
		}

		var regeneration = ModifierCatalog.Bonus(GameModifier.HealthRegeneration, ModifierStacks);
		if (!IsDead && Health < MaxHealth && regeneration > 0f && Time.Delta > 0f)
		{
			RestoreHealth(regeneration * Time.Delta);
		}
	}

	public void ApplyStun(float duration)
	{
		if (!Networking.IsHost || !float.IsFinite(duration) || duration <= 0f)
		{
			Log.Error("Applying a stun requires the host and a finite positive duration.");
			return;
		}

		if (!Active || Health <= 0f)
		{
			return;
		}

		StunEndTime = System.MathF.Max(StunEndTime, Time.Now + duration);
		StopMovement();
	}

	private void StopMovement()
	{
		Controller.WishVelocity = Vector3.Zero;
		if (Controller.Body.IsValid())
		{
			var velocity = Controller.Body.Velocity;
			Controller.Body.Velocity = new Vector3(0f, 0f, velocity.z);
		}
	}
	// The owner hears their own progress as the synced values change.
	private void PlayProgressSounds()
	{
		if (Level > _heardLevel)
		{
			GameSounds.Play(GameSounds.LevelUp);
		}
		else if (Experience > _heardExperience)
		{
			GameSounds.Play(GameSounds.ExperiencePickup);
		}

		_heardLevel = Level;
		_heardExperience = Experience;
	}

	// Runs on every client so everyone hides the dead player's body and the owner takes off as a UAV.
	private void UpdateDeadState()
	{
		bool isDead = IsDead;
		if (isDead == _wasDead)
		{
			return;
		}

		_wasDead = isDead;
		GameSounds.Play(path: isDead ? GameSounds.PlayerDeath : GameSounds.PlayerRevive, position: WorldPosition);
		Controller.Enabled = !isDead;
		if (Controller.Body.IsValid())
		{
			Controller.Body.MotionEnabled = !isDead;
		}

		if (Controller.Renderer.IsValid())
		{
			Controller.Renderer.GameObject.Enabled = !isDead;
		}

		if (isDead && !IsProxy)
		{
			WorldPosition += Vector3.Up * UavAltitude;
		}
	}

	// Camera-relative WASD flight. The owner moves the object; the host reads its position to detect flare claims.
	private void UpdateUav()
	{
		Rotation cameraRotation = Rotation.LookAt(-UavCameraOffset, Vector3.Up);
		Rotation movementRotation = Rotation.FromYaw(cameraRotation.Angles().yaw);
		Vector3 moveInput = GamePauseMenu.IsOpen ? Vector3.Zero : Input.AnalogMove;
		Vector3 move = movementRotation * moveInput.WithZ(0f);
		WorldPosition += move * UavSpeed * Time.Delta;

		CameraComponent camera = Scene.Camera;
		if (!camera.IsValid())
		{
			return;
		}

		camera.WorldPosition = WorldPosition + UavCameraOffset;
		camera.WorldRotation = cameraRotation;
	}

	/// <summary>Equip a weapon on the host while preserving the player's modifier stacks.</summary>
	public bool EquipWeapon(GameWeaponDefinition weapon)
	{
		if (!Networking.IsHost)
		{
			Log.Error("Weapons must be equipped on the host.");
			return false;
		}

		if (weapon == null)
		{
			Log.Error("Cannot equip a missing weapon definition.");
			return false;
		}

		if (!weapon.Validate())
		{
			return false;
		}

		EquippedWeapon = weapon;
		return true;
	}

	[Rpc.Host(NetFlags.OwnerOnly)]
	public void DebugKill()
	{
		GameDebugTools.Kill(this);
	}

	[Rpc.Host(NetFlags.OwnerOnly)]
	public void DebugToggleGodMode()
	{
		GameDebugTools.ToggleGodMode(this);
	}

	[Rpc.Host(NetFlags.OwnerOnly)]
	public void DebugToggleAttackHitboxes()
	{
		GameDebugTools.ToggleAttackHitboxes(this);
	}

	[Rpc.Host(NetFlags.OwnerOnly)]
	public void DebugSpawnFlarePickup()
	{
		GameDebugTools.SpawnFlarePickup(this);
	}

	[Rpc.Host(NetFlags.OwnerOnly)]
	public void DebugSpawnArmorPickup()
	{
		GameDebugTools.SpawnArmorPickup(this);
	}

	[Rpc.Host(NetFlags.OwnerOnly)]
	public void DebugGiveGrenades()
	{
		GameDebugTools.GiveGrenades(this);
	}

	[Rpc.Host(NetFlags.OwnerOnly)]
	public void DebugGiveSentryKit()
	{
		GameDebugTools.GiveSentryKit(this);
	}

	[Rpc.Host(NetFlags.OwnerOnly)]
	public void DebugSpawnCrate()
	{
		GameDebugTools.SpawnCrate(this);
	}

	[Rpc.Host(NetFlags.OwnerOnly)]
	public void DebugGrantModifier(GameModifier modifier)
	{
		var gameManager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		if (!Active || IsDead || IsRoundOver
			|| (gameManager != null && gameManager.State != GameState.InProgress))
		{
			Log.Warning("Rejected a debug modifier grant for an inactive player or ended round.");
			return;
		}

		GameDebugTools.GrantModifier(this, modifier);
	}

	protected override void OnDamaged(Vector3 hitDirection)
	{
		if (!IsDead && !IsTakingPunch)
		{
			GameSounds.Broadcast(path: GameSounds.PlayerHurt, position: WorldPosition);
		}
	}

	protected override void OnHealthDepleted()
	{
		DeathTime = Time.Now;
		ClearForceField();
	}

	private void SetForceFieldState(ForceFieldState state)
	{
		ForceFieldHits = state.Hits;
		ForceFieldRechargeRemaining = state.RechargeRemaining;
	}

	private void ClearForceField()
	{
		SetForceFieldState(new ForceFieldState(0, HasForceField ? ForceFieldRechargeSeconds : 0f));
	}

	private void UpdateForceField()
	{
		if (!Networking.IsHost)
		{
			return;
		}

		if (!HasForceField || IsDead || IsRoundOver)
		{
			ClearForceField();
			return;
		}

		var state = new ForceFieldState(ForceFieldHits, ForceFieldRechargeRemaining);
		var next = state.Advance(
			elapsed: Time.Delta,
			capacity: ForceFieldCapacity,
			rechargeSeconds: ForceFieldRechargeSeconds
		);
		SetForceFieldState(next);
	}

	protected override bool TryAbsorbIncomingHit()
	{
		if (!Active || IsRoundOver || !HasForceField)
		{
			return false;
		}

		var state = new ForceFieldState(ForceFieldHits, ForceFieldRechargeRemaining);
		if (!state.TryAbsorb(rechargeSeconds: ForceFieldRechargeSeconds, next: out var next))
		{
			return false;
		}

		SetForceFieldState(next);
		return true;
	}

	/// <summary>Host only. Revives a dead player at the given ground position with partial health and a short grace period.</summary>
	public bool ReviveAt(Vector3 groundPosition)
	{
		if (!Networking.IsHost || !IsDead)
		{
			return false;
		}

		if (!Revive(MaxHealth * ReviveHealthFraction))
		{
			return false;
		}

		_invulnerableUntil = Time.Now + ReviveInvulnerableSeconds;
		GamePlayerStats.Record(this, GameStatKeys.TimesRevived);
		BloodOffset = base.BloodAmount;
		TeleportTo(groundPosition);
		return true;
	}

	// A player's position is owned by their client, so the host asks the owner to move them.
	[Rpc.Owner]
	private void TeleportTo(Vector3 position)
	{
		WorldPosition = position;
		// Other players should not see the body slide down from the UAV.
		GameObject.Network.ClearInterpolation();
		if (Controller.Body.IsValid())
		{
			Controller.Body.Velocity = Vector3.Zero;
		}
	}

	[Rpc.Host(NetFlags.OwnerOnly)]
	public void RescueSurvivor(GameSurvivor survivor)
	{
		if (!survivor.IsValid() || survivor.Scene != Scene)
		{
			Log.Warning("Rejected a missing survivor rescue.");
			return;
		}

		survivor.TryRescue(this);
	}

	[Rpc.Host(NetFlags.OwnerOnly)]
	public void PickupWeapon(GameLootPickup pickup)
	{
		if (!pickup.IsValid() || pickup.Scene != Scene)
		{
			Log.Warning("Rejected a missing weapon pickup.");
			return;
		}

		pickup.TryEquip(this);
	}

	/// <summary>
	/// Owner only. Gets the shot's muzzle position, its flat direction, and how far along it the cursor is.
	/// </summary>
	public bool TryGetShotTransform(
		out Vector3 origin,
		out Vector3 forward,
		out float aimDistance
	)
	{
		origin = default;
		forward = default;
		aimDistance = 0f;
		var heldWeapon = GetComponent<GamePlayerHeldWeaponModel>();
		if (!heldWeapon.IsValid())
		{
			Log.Error("GamePlayer requires a held weapon model to fire.");
			return false;
		}

		if (!_hasAim || !heldWeapon.TryGetMuzzlePosition(out origin))
		{
			return false;
		}

		forward = Rotation.FromYaw(Controller.EyeAngles.yaw).Forward;
		var cursorDistance = (_aimPoint - origin).Dot(forward);
		aimDistance = System.MathF.Max(MinimumConvergeDistance, cursorDistance);
		return true;
	}

	private void FireWeapon()
	{
		var hasShot = TryGetShotTransform(
			origin: out var origin,
			forward: out var forward,
			aimDistance: out var aimDistance
		);
		if (!hasShot)
		{
			return;
		}

		var extraBullets = GameShotModifiers.ExtraBulletCount(ModifierStacks, () => Game.Random.Float());
		var bulletCount = EquippedWeapon.BulletsPerShot + extraBullets;
		var damageMultiplier = GameShotModifiers.DamageMultiplier(
			stacks: ModifierStacks,
			shotsSincePowerShot: ref _shotsSincePowerShot
		);
		if (EquippedWeapon.Attack == GameWeaponAttack.Melee)
		{
			SwingWeapon(
				forward: forward,
				bonusBullets: extraBullets,
				damageMultiplier: damageMultiplier
			);
			return;
		}

		for (var i = 0; i < bulletCount; i++)
		{
			var angle = GameShotModifiers.BulletAngle(
				index: i,
				bulletCount: bulletCount,
				baseBulletCount: EquippedWeapon.BulletsPerShot,
				spreadDegrees: EquippedWeapon.SpreadDegrees
			);
			var direction = Rotation.FromYaw(angle) * forward;
			GameWeaponProjectile.Spawn(
				shooter: this,
				weapon: EquippedWeapon,
				position: origin,
				direction: direction,
				range: EffectiveAttackRange,
				convergeDistance: aimDistance,
				damageMultiplier: damageMultiplier
			);
		}

		PlayFire((int)EquippedWeapon.HoldType);
	}

	private void SwingWeapon(
		Vector3 forward,
		int bonusBullets,
		float damageMultiplier
	)
	{
		var swingDegrees = MeleeArc.SwingDegrees(baseDegrees: EquippedWeapon.SwingDegrees, bonusBullets: bonusBullets);
		var weapon = EquippedWeapon;
		var swingDuration = System.MathF.Min(WeaponSwing.MaximumDuration, EffectiveAttackInterval);
		_swingContactTime = Time.Now + swingDuration * WeaponSwing.ContactTime;
		_pendingSwing = () => GameMeleeAttack.Swing(
			player: this,
			weapon: weapon,
			forward: forward,
			swingDegrees: swingDegrees,
			bonusBullets: bonusBullets,
			damageMultiplier: damageMultiplier
		);
		PlaySwing(
			forward: forward,
			range: EffectiveAttackRange,
			swingDegrees: swingDegrees,
			attackInterval: EffectiveAttackInterval
		);
	}

	/// <summary>The shooter detects its own hits so they match what it sees; the host applies the results.</summary>
	[Rpc.Host(NetFlags.OwnerOnly)]
	internal void ReportBulletHit(
		GameEntity target,
		Vector3 direction,
		float damage,
		float splashDamage,
		float slowDuration,
		float criticalDamageMultiplier,
		GameDamageType effectType
	)
	{
		// Another bullet may have removed the target while this report was in transit.
		if (!target.IsValid())
		{
			return;
		}

		var effectDefinition = DamageEffectCatalog.All.FirstOrDefault(effect => effect.Type == effectType
			&& effect.Unlock.HasValue && ModifierStacks(effect.Unlock.Value) > 0);
		var effect = effectDefinition?.Resolve(ModifierStacks).WithDamageMultiplier(criticalDamageMultiplier);
		GameBulletHit.Apply(
			shooter: this,
			target: target,
			direction: direction,
			damage: damage,
			splashDamage: splashDamage,
			slowDuration: slowDuration,
			effect: effect
		);
	}

	public void AddExperience(int amount)
	{
		if (!Networking.IsHost)
		{
			Log.Error("Experience must be granted on the host.");
			return;
		}

		if (amount <= 0)
		{
			Log.Error("Experience must be a positive amount.");
			return;
		}

		Experience += amount;
		while (Experience >= ExperienceToNextLevel)
		{
			Experience -= ExperienceToNextLevel;
			Level++;
			OnLevelUp();
		}
	}

	private void OnLevelUp()
	{
		if (Stats.IsValid())
		{
			Stats.RecordLevel(Level);
		}
		else
		{
			Log.Error("GamePlayer requires a GamePlayerStats component to record level history.");
		}

		QueueModifierChoice();
	}

	private void QueueModifierChoice()
	{
		PendingModifierChoices++;
		if (PendingModifierChoices == 1)
		{
			RollModifierOffer();
		}
	}

	private void RollModifierOffer(IReadOnlyList<GameModifier> previousOffer = null)
	{
		var options = ModifierCatalog.RollOffer(
			getModifierPickCount: ModifierStacks,
			random: () => Game.Random.Float(),
			previousOffer: previousOffer
		);

		ModifierOptions.Clear();
		ModifierOptions.AddRange(options);
		ModifierOfferId++;
	}

	[Rpc.Host(NetFlags.OwnerOnly)]
	public void RerollModifiers(int offerId)
	{
		var gameManager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		if (!CanRerollModifiers || offerId != ModifierOfferId
			|| (gameManager != null && gameManager.State != GameState.InProgress))
		{
			Log.Warning("Rejected an unavailable or outdated modifier reroll.");
			return;
		}

		var previousOffer = CurrentModifierOffer();
		RollModifierOffer(previousOffer: previousOffer);
		RerollDice--;
		GamePlayerStats.Record(this, GameStatKeys.TimesRerolled);
	}

	[Rpc.Host(NetFlags.OwnerOnly)]
	public void SelectModifier(int offerId, GameModifier modifier)
	{
		var gameManager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		if (!Active || (gameManager != null && gameManager.State != GameState.InProgress)
			|| PendingModifierChoices <= 0 || offerId != ModifierOfferId
			|| !ModifierOptions.Contains(modifier)
			|| !ModifierCatalog.Get(modifier).IsAvailable(ModifierStacks))
		{
			Log.Warning("Rejected an unavailable or outdated modifier choice.");
			return;
		}

		var definition = ModifierCatalog.Get(modifier);
		definition.ApplyTo(this);

		GamePlayerStats.Record(this, GameStatKeys.ModifierPicked(modifier));
		PendingModifierChoices--;
		// Invalidate the consumed offer so duplicate clicks cannot spend the next queued choice.
		if (PendingModifierChoices > 0)
		{
			RollModifierOffer();
		}
		else
		{
			ModifierOfferId++;
		}
	}

	void IModifierRecipient.AddModifierStack(GameModifier modifier)
	{
		// Keep the existing replicated counters; behavior belongs to the catalog entry.
		switch (modifier)
		{
			case GameModifier.AttackSpeed:
				AttackSpeedStacks++;
				break;
			case GameModifier.Vitality:
				VitalityStacks++;
				break;
			default:
				EffectModifierStacks[modifier] = ModifierStacks(modifier) + 1;
				if (modifier == GameModifier.ForceField)
				{
					var charged = ForceFieldState.Charged(ForceFieldCapacity);
					SetForceFieldState(charged);
				}
				break;
		}
	}

	void IModifierRecipient.IncreaseMaxHealth(float amount)
	{
		IncreaseMaxHealth(amount);
	}

	[Rpc.Broadcast(NetFlags.OwnerOnly)]
	private void PlayFire(int holdType)
	{
		var fireSound = EquippedWeapon?.FireSound;
		if (fireSound != null)
		{
			GameSounds.PlayAttack(
				path: fireSound.ResourcePath,
				position: WorldPosition,
				attackerId: GameObject.Id
			);
		}

		if (!Controller.Renderer.IsValid())
		{
			Log.Error("GamePlayer requires an animated renderer to fire.");
			return;
		}

		Controller.Renderer.Set("holdtype", holdType);
		Controller.Renderer.Set("b_attack", true);
		GetComponent<CharacterLocomotion>()?.PlayRecoil();
	}

	[Rpc.Broadcast(NetFlags.OwnerOnly)]
	private void PlaySwing(
		Vector3 forward,
		float range,
		float swingDegrees,
		float attackInterval
	)
	{
		var fireSound = EquippedWeapon?.FireSound;
		if (fireSound != null)
		{
			GameSounds.PlayAttack(
				path: fireSound.ResourcePath,
				position: WorldPosition,
				attackerId: GameObject.Id
			);
		}

		GetComponent<CharacterLocomotion>()?.PlaySwing(attackInterval);
		var duration = System.MathF.Min(WeaponSwing.MaximumDuration, attackInterval);
		MeleeSwingVisual.Spawn(
			player: this,
			forward: forward,
			range: range,
			swingDegrees: swingDegrees,
			duration: duration
		);
	}

	protected override void OnPreRender()
	{
		if (Controller.Renderer.IsValid())
		{
			if (EquippedWeapon != null)
			{
				Controller.Renderer.Set("holdtype", (int)EquippedWeapon.HoldType);
			}
		}
	}

	protected override void OnDisabled()
	{
		base.OnDisabled();
		if (!IsProxy)
		{
			Mouse.CursorType = "default";
			ControllerInput.ReleaseCursor();
		}

		if (!IsProxy && Controller.IsValid())
		{
			Controller.WishVelocity = Vector3.Zero;
		}
	}
}

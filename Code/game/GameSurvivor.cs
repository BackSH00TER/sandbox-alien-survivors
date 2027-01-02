using Sandbox;

/// <summary>A host-owned allied pawn. Rescue changes its leader, never its network owner or faction.</summary>
public sealed class GameSurvivor : GameEntity, IGameArmedPawn
{
	public const float RescueRange = 96f;
	public const string RescuedMoment = "Survivor rescued";
	private const float ThinkInterval = 0.25f;
	private const float RejoinGraceSeconds = 15f;
	[Property, RequireComponent] public PlayerController Controller { get; set; }
	[Property, Sync(SyncFlags.FromHost)] public bool CanDie { get; set; } = true;
	[Sync(SyncFlags.FromHost)] public GameWeaponDefinition EquippedWeapon { get; private set; }
	[Sync(SyncFlags.FromHost)] public GamePlayer Leader { get; private set; }
	[Sync(SyncFlags.FromHost)] public ulong LeaderSteamId { get; private set; }
	[Sync(SyncFlags.FromHost)] public int FormationSlot { get; private set; }
	[Sync(SyncFlags.FromHost)] private bool IsExtracted { get; set; }
	[Sync(SyncFlags.FromHost)] private bool WaitingForLeader { get; set; }
	[Sync(SyncFlags.FromHost)] private TimeSince SinceLeaderMissing { get; set; }
	[Sync(SyncFlags.FromHost)] private bool WasRescued { get; set; }
	public bool IsRecruited => LeaderSteamId != 0;
	public bool IsDead => Health <= 0f;
	public bool IsDowned => !IsRecruited && !IsDead;
	[Sync(SyncFlags.FromHost)] public bool IsPickupBoarded { get; private set; }
	public override bool CanTakeDamage => IsRecruited && CanDie && !IsDead && !IsPickupBoarded;
	public override bool CanBeTargetedByEnemies => CanTakeDamage;
	public override float EnemyTargetRadius => Controller.BodyRadius;
	private NavMeshAgent _navigation;
	private GamePlayerHeldWeaponModel _heldWeapon;
	private GameEnemy _target;
	private float _nextThink;
	private float _nextShot;
	private Vector3 _destination;

	public static GameSurvivor Spawn(
		Vector3 position,
		GameWeaponDefinition weapon,
		bool canDie,
		float health
	)
	{
		if (!Networking.IsHost || weapon == null || !weapon.Validate() || !float.IsFinite(health) || health <= 0f)
		{
			Log.Error("Survivor spawning requires the host, a valid weapon and positive finite health.");
			return null;
		}

		if (!TryGroundedSpawnPosition(candidate: position, position: out position))
		{
			Log.Warning("Survivor spawning requires terrain-grounded feet and clear space for its resting body.");
			return null;
		}
		// Reuse the authored human rig/controller without ever starting a player, camera or stats component.
		var config = new CloneConfig
		{
			Transform = new Transform(position),
			StartEnabled = false
		};
		var obj = GameObject.Clone("prefabs/game_player.prefab", config);
		if (!obj.IsValid())
		{
			Log.Error("Survivors require prefabs/game_player.prefab.");
			return null;
		}

		obj.GetComponent<GamePlayer>(true)?.Destroy();
		obj.GetComponent<GamePlayerStats>(true)?.Destroy();
		obj.GetComponentInChildren<GamePlayerHealthbar>(true)?.GameObject.Destroy();
		obj.Name = "Stranded Survivor";
		var survivor = obj.AddComponent<GameSurvivor>();
		survivor.Controller = obj.GetComponent<PlayerController>(true);
		survivor.EquippedWeapon = weapon;
		survivor.CanDie = canDie;
		survivor.MaxHealth = health;
		if (!survivor.Controller.IsValid() || !obj.GetComponent<CharacterLocomotion>(true).IsValid())
		{
			obj.Destroy();
			Log.Error("Survivors require the authored human controller and locomotion.");
			return null;
		}

		obj.NetworkMode = NetworkMode.Object;
		obj.Enabled = true;
		var options = new NetworkSpawnOptions
		{
			OrphanedMode = NetworkOrphaned.Host,
			OwnerTransfer = OwnerTransfer.Fixed,
			AlwaysTransmit = true,
			StartEnabled = true
		};
		if (!obj.NetworkSpawn(options))
		{
			obj.Destroy();
			Log.Error("Failed to network-spawn survivor.");
			return null;
		}

		return survivor;
	}

	internal static bool TryGroundedSpawnPosition(Vector3 candidate, out Vector3 position)
	{
		var scene = Game.ActiveScene;
		var ground = scene.Trace.FromTo(
			from: candidate + Vector3.Up * 80f,
			to: candidate - Vector3.Up * 120f
		).IgnoreDynamic().Run();
		position = ground.EndPosition + Vector3.Up * 2f;
		if (!ground.Hit || ground.StartedSolid || ground.Normal.z < 0.9f)
		{
			return false;
		}

		var bounds = new BBox(
			mins: new Vector3(
				x: -110f,
				y: -110f,
				z: 2f
			),
			maxs: new Vector3(
				x: 110f,
				y: 110f,
				z: 100f
			)
		);
		var clearance = scene.Trace.Box(
			bbox: bounds,
			from: position,
			to: position
		).IgnoreDynamic().Run();
		return !clearance.Hit && !clearance.StartedSolid;
	}

	protected override void OnStart()
	{
		base.OnStart();
		GameObject.Tags.Add(PlayerCollisionTag);
		GameObject.Tags.Add(SurvivorCollisionTag);
		Controller.Renderer.GameObject.Tags.Add(PlayerCollisionTag);
		Controller.Renderer.GameObject.Tags.Add(SurvivorCollisionTag);
		var hasAlliedCollisionTag = AddCollisionTag(Controller.Body, PlayerCollisionTag);
		var hasSurvivorCollisionTag = AddCollisionTag(Controller.Body, SurvivorCollisionTag);
		if (!hasAlliedCollisionTag || !hasSurvivorCollisionTag)
		{
			Log.Error("Survivors require physics shapes to assign their allied collision tag.");
		}

		Controller.UseInputControls = false;
		Controller.UseLookControls = false;
		Controller.UseCameraControls = false;
		Controller.RunByDefault = false;
		Controller.Renderer.Tint = new Color(
			r: 0.6f,
			g: 1f,
			b: 0.7f
		);
		_heldWeapon = GameObject.GetOrAddComponent<GamePlayerHeldWeaponModel>();
		_heldWeapon.Flags |= ComponentFlags.NotNetworked | ComponentFlags.NotSaved;
	}

	public static GameSurvivor FindNearestRescue(GamePlayer player)
	{
		if (!player.IsValid() || !player.Active || player.IsDead || player.IsRoundOver)
		{
			return null;
		}

		GameSurvivor nearest = null;
		var distanceSquared = RescueRange * RescueRange;
		foreach (var survivor in player.Scene.GetAllComponents<GameSurvivor>())
		{
			var distance = (survivor.WorldPosition - player.WorldPosition).LengthSquared;
			if (distance <= distanceSquared && survivor.CanRescue(player))
			{
				nearest = survivor;
				distanceSquared = distance;
			}
		}

		return nearest;
	}

	private bool CanRescue(GamePlayer player)
	{
		if (!Active || IsDead || IsRecruited || !player.IsValid() || !player.Active
			|| player.Scene != Scene || player.IsDead || player.IsRoundOver
			|| player.IsInExtractionTransport
			|| !RoundManager.IsValid() || RoundManager.State != GameState.InProgress
			|| (WorldPosition - player.WorldPosition).LengthSquared > RescueRange * RescueRange)
		{
			return false;
		}

		var height = Vector3.Up * GameWeaponProjectile.CollisionHeight;
		var trace = Scene.Trace.FromTo(player.WorldPosition + height, WorldPosition + height)
			.IgnoreGameObjectHierarchy(player.GameObject)
			.IgnoreGameObjectHierarchy(GameObject)
			.Run();
		return !trace.Hit && !trace.StartedSolid;
	}

	internal bool TryRescue(GamePlayer player)
	{
		if (!Networking.IsHost || IsProxy || !CanRescue(player))
		{
			Log.Warning("Rejected an unavailable, obstructed or out-of-range survivor rescue.");
			return false;
		}

		ulong steamId = player.GameObject.Network.Owner?.SteamId ?? 0UL;
		if (steamId == 0)
		{
			Log.Warning("Survivor rescue requires a connected player owner.");
			return false;
		}

		var usedSlots = Scene.GetAllComponents<GameSurvivor>()
			.Where(survivor => survivor != this && survivor.IsRecruited && survivor.LeaderSteamId == steamId)
			.Select(survivor => survivor.FormationSlot)
			.ToHashSet();
		var slot = 0;
		while (usedSlots.Contains(slot))
		{
			slot++;
		}

		FormationSlot = slot;
		Leader = player;
		LeaderSteamId = steamId;
		WaitingForLeader = false;
		_nextThink = 0f;
		player.InvalidateHealthPickupSurvivors();
		if (!WasRescued)
		{
			WasRescued = true;
			RoundManager.RecordRoundMoment(label: RescuedMoment, icon: "person");
		}
		GameSounds.Broadcast(path: GameSounds.LootPickup, position: WorldPosition);
		return true;
	}

	/// <summary>Consumes a follower without killing it. The host caller validates the zone and records totals.</summary>
	public bool TryExtract(GamePlayer expectedLeader)
	{
		if (!Networking.IsHost || !this.IsValid() || IsProxy || IsExtracted || !Active || IsDead
			|| !IsRecruited || !RoundManager.IsValid() || RoundManager.State != GameState.InProgress
			|| !expectedLeader.IsValid() || !expectedLeader.Active || expectedLeader.IsDead
			|| expectedLeader.Scene != Scene)
		{
			Log.Warning("Rejected extraction of an unavailable survivor or leader outside an active host round.");
			return false;
		}

		ulong expectedSteamId = expectedLeader.GameObject.Network.Owner?.SteamId ?? 0UL;
		if (expectedSteamId == 0 || expectedSteamId != LeaderSteamId)
		{
			Log.Warning("Survivor extraction requires the recruited leader's connected owner.");
			return false;
		}

		IsExtracted = true;
		GameObject.Destroy();
		return true;
	}

	internal void SetPickupBoarded(
		GameExtraction extraction,
		GamePlayer expectedLeader,
		bool boarded
	)
	{
		if (!Networking.IsHost || !extraction.IsValid() || extraction.Scene != Scene
			|| !IsRecruited || IsDead || !Active)
		{
			Log.Warning("Survivor boarding requires its living connected leader and host extraction controller.");
			return;
		}

		if (boarded && (!expectedLeader.IsValid() || expectedLeader.GameObject.Network.Owner?.SteamId != LeaderSteamId
			|| extraction.Phase != ExtractionPhase.Boarding || !extraction.IsBoarded(expectedLeader)
			|| (!IsPickupBoarded && !extraction.InBoardingZone(WorldPosition))))
		{
			Log.Warning("Survivors must reach the pickup beside an aboard leader before boarding.");
			return;
		}

		IsPickupBoarded = boarded;
		StopNavigation();
		if (!boarded)
		{
			WorldPosition = expectedLeader.IsValid()
				? expectedLeader.WorldPosition + Vector3.Backward * 35f
				: extraction.LandingPosition + Vector3.Left * 135f + Vector3.Up * 2f;
		}
	}

	protected override void OnFixedUpdate()
	{
		if (Networking.IsHost && (!RoundManager.IsValid() || RoundManager.State != GameState.InProgress || IsDead))
		{
			GameObject.Destroy();
			return;
		}

		if (IsPickupBoarded && RoundManager.IsValid() && RoundManager.Extraction.IsValid())
		{
			if (Networking.IsHost && Time.Now >= _nextThink)
			{
				_nextThink = Time.Now + ThinkInterval;
				UpdateLeader();
				if (!IsRecruited)
				{
					IsPickupBoarded = false;
					WorldPosition = RoundManager.Extraction.LandingPosition + Vector3.Left * 135f + Vector3.Up * 2f;
				}
			}

			if (!IsPickupBoarded)
			{
				Controller.Enabled = true;
				Controller.Body.MotionEnabled = true;
				Controller.ColliderObject.Enabled = true;
				return;
			}
			Controller.Enabled = false;
			Controller.Body.MotionEnabled = false;
			Controller.ColliderObject.Enabled = false;
			Controller.WishVelocity = Vector3.Zero;
			if (!IsProxy || Networking.IsHost)
			{
				WorldPosition = RoundManager.Extraction.SurvivorCabinPosition(this);
			}
			return;
		}

		Controller.Enabled = true;
		Controller.Body.MotionEnabled = true;
		Controller.ColliderObject.Enabled = true;
		if (!Networking.IsHost || IsProxy)
		{
			return;
		}

		Controller.WishVelocity = Vector3.Zero;
		if (!IsRecruited)
		{
			return;
		}

		if (Time.Now >= _nextThink)
		{
			_nextThink = Time.Now + ThinkInterval;
			UpdateLeader();
			if (Leader.IsValid() && IsRecruited)
			{
				UpdateDestination();
				SelectTarget();
			}
		}

		if (!Leader.IsValid() || !IsRecruited || Leader.IsDead)
		{
			StopNavigation();
			return;
		}

		FollowLeader();
		UpdateWeapon();
	}

	private void UpdateLeader()
	{
		if (!Leader.IsValid() || !Leader.Active)
		{
			Leader = Scene.GetAllComponents<GamePlayer>().FirstOrDefault(player => player.Active
				&& player.GameObject.Network.Owner?.SteamId == LeaderSteamId);
		}

		if (Leader.IsValid())
		{
			WaitingForLeader = false;
			if (!Leader.IsDead)
			{
				return;
			}
		}
		else
		{
			if (!WaitingForLeader)
			{
				WaitingForLeader = true;
				SinceLeaderMissing = 0f;
			}

			if (SinceLeaderMissing < RejoinGraceSeconds)
			{
				return;
			}
		}

		// A living teammate may recruit an abandoned survivor; no automatic reward or reassignment.
		Leader = null;
		LeaderSteamId = 0;
		WaitingForLeader = false;
		_target = null;
		StopNavigation();
	}

	private void UpdateDestination()
	{
		var offset = SurvivorFormation.Offset(FormationSlot);
		_destination = Leader.WorldPosition + offset;
		if (!_navigation.IsValid())
		{
			_navigation = GameObject.AddComponent<NavMeshAgent>();
			_navigation.Flags |= ComponentFlags.NotNetworked | ComponentFlags.NotSaved;
			_navigation.Height = Controller.BodyHeight;
			_navigation.Radius = Controller.BodyRadius;
			_navigation.UpdatePosition = false;
			_navigation.UpdateRotation = false;
			_navigation.Separation = 0f;
		}

		_navigation.SetAgentPosition(WorldPosition);
		_navigation.MoveTo(_destination);
	}

	private void FollowLeader()
	{
		var offset = (_destination - WorldPosition).WithZ(0f);
		if (offset.LengthSquared <= 24f * 24f)
		{
			StopNavigation();
			return;
		}

		var speed = System.MathF.Max(180f, Leader.Controller.WalkSpeed * 1.2f);
		Vector3 velocity;
		if (Scene.NavMesh.IsEnabled && _navigation.IsValid())
		{
			_navigation.MaxSpeed = speed;
			_navigation.Acceleration = 600f;
			_navigation.SetAgentPosition(WorldPosition);
			_navigation.Velocity = Controller.Velocity.WithZ(0f);
			velocity = _navigation.WishVelocity.WithZ(0f);
		}
		else
		{
			velocity = offset.Normal * speed;
		}

		Controller.WishVelocity = velocity.LengthSquared > speed * speed ? velocity.Normal * speed : velocity;
		if (!_target.IsValid() && velocity.LengthSquared > 1f)
		{
			Controller.EyeAngles = Rotation.LookAt(velocity).Angles();
		}
	}

	private void SelectTarget()
	{
		_target = GameAlliedCombat.FindTarget(
			ally: this,
			range: EquippedWeapon.Range,
			horizontalRange: true
		);
	}

	private void UpdateWeapon()
	{
		if (!_target.IsValid() || !_target.Active || !_target.CanTakeDamage || _target.Health <= 0f)
		{
			return;
		}

		var offset = (_target.WorldPosition - WorldPosition).WithZ(0f);
		if (offset.LengthSquared <= 1f || offset.LengthSquared > EquippedWeapon.Range * EquippedWeapon.Range)
		{
			return;
		}

		var forward = offset.Normal;
		Controller.EyeAngles = Rotation.LookAt(forward).Angles();
		if (Time.Now < _nextShot || !GameAlliedCombat.HasClearShot(ally: this, enemy: _target)
			|| !_heldWeapon.TryGetMuzzlePosition(out var muzzle))
		{
			return;
		}

		_nextShot = Time.Now + 1f / EquippedWeapon.FireRate;
		forward = (_target.WorldPosition - muzzle).WithZ(0f).Normal;
		for (var i = 0; i < EquippedWeapon.BulletsPerShot; i++)
		{
			var angle = GameShotModifiers.BulletAngle(
				index: i,
				bulletCount: EquippedWeapon.BulletsPerShot,
				baseBulletCount: EquippedWeapon.BulletsPerShot,
				spreadDegrees: EquippedWeapon.SpreadDegrees
			);
			var direction = Rotation.FromYaw(angle) * forward;
			GameWeaponProjectile.SpawnCompanion(
				shooter: this,
				weapon: EquippedWeapon,
				position: muzzle,
				direction: direction
			);
		}

		PlayFire();
	}

	[Rpc.Broadcast(NetFlags.HostOnly)]
	private void PlayFire()
	{
		GetComponent<CharacterLocomotion>().PlayRecoil();
		if (EquippedWeapon.FireSound != null)
		{
			Sound.Play(EquippedWeapon.FireSound, WorldPosition);
		}
	}

	private void StopNavigation()
	{
		if (_navigation.IsValid())
		{
			_navigation.Stop();
		}
	}

	protected override void OnHealthDepleted()
	{
		if (RoundManager.IsValid() && RoundManager.State == GameState.InProgress)
		{
			RoundManager.RecordRoundMoment(label: "Survivor lost", icon: "person_off");
		}

		GameObject.Destroy();
	}

	protected override void OnDisabled()
	{
		base.OnDisabled();
		if (Controller.IsValid())
		{
			Controller.WishVelocity = Vector3.Zero;
		}

		StopNavigation();
	}
}

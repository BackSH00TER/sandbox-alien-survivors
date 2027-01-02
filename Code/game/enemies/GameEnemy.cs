using Sandbox;

/// <summary>Shared enemy lifecycle and default melee combat. Variants override only their specialized behavior.</summary>
public class GameEnemy : GameEntity
{
	public override bool CanTakeDamage => Health > 0f && !IsDescending;
	[Sync(SyncFlags.FromHost)] private float SlowEndTime { get; set; }
	public float MovementMultiplier => Time.Now < SlowEndTime ? GameShotModifiers.SlowMultiplier : 1f;

	public void ApplySlow(float duration)
	{
		if (!Networking.IsHost || !float.IsFinite(duration) || duration <= 0f)
		{
			Log.Error("Applying a slow requires the host and a finite positive duration.");
			return;
		}
		if (!Active || !CanTakeDamage)
		{
			return;
		}

		SlowEndTime = System.MathF.Max(SlowEndTime, Time.Now + duration);
	}

	public void ApplyDamageEffect(DamageEffectSettings settings, GameEntity attacker)
	{
		ApplyEnemyDamageEffect(
			enemy: this,
			settings: settings,
			attacker: attacker
		);
	}

	public virtual GameEnemyKind Kind => GameEnemyKind.Melee;
	[Property, Sync(SyncFlags.FromHost), Description("Shows an above-target healthbar for a miniboss without changing its enemy type or combat behavior.")] public bool IsMiniboss { get; set; }

	[Property, RequireComponent] public PlayerController Controller { get; set; }
	[Property, Group("Movement"), Range(0f, 1000f), Description("Pursuit speed for melee and exploding enemies, in world units per second.")] public float MoveSpeed { get; set; } = 100f;
	[Property, Group("Movement"), Range(0f, 1000f), Description("Pursuit and wandering speed for ranged enemies, in world units per second.")] public float RangedMoveSpeed { get; set; } = 77f;
	[Property, Group("Movement"), Range(1f, 2000f), Description("Maximum pursuit velocity change per second. Attack lunges use their own speed.")] public float PursuitAcceleration { get; set; } = 400f;
	[Property, Group("Movement"), Range(0.1f, 20f), Description("How quickly enemies turn toward their target. Higher values turn faster.")] public float PursuitTurnSpeed { get; set; } = 4f;
	[Property, Group("Movement"), Range(1f, 200f), Description("Minimum crowd-spacing radius, in world units. Expands to fit larger enemy bodies.")] public float SeparationRadius { get; set; } = 48f;
	[Property, Group("Movement"), Range(0f, 500f), Description("Maximum combined spacing velocity. Crowd size cannot increase it beyond this limit or raise pursuit above its normal speed.")] public float SeparationSpeed { get; set; } = 100f;
	[Property, Range(1f, 200f), Description("Distance at which the enemy starts winding up a punch.")] public virtual float PunchRange { get; set; } = 64f;
	[Property, Range(1f, 200f), Description("Reach of the punch when the lunge ends.")] public virtual float PunchHitRange { get; set; } = 60f;
	[Property, Range(0.1f, 10f)] public float PunchInterval { get; set; } = 1f;
	[Property, Range(0f, 2f)] public float PunchWindup { get; set; } = 0.15f;
	[Property, Group("Melee Attack"), Range(0f, 200f), Description("Distance the enemy lunges after the windup, in the direction its target was when the lunge began.")] public float PunchLungeDistance { get; set; } = 60f;
	[Property, Group("Melee Attack"), Range(0.05f, 1f), Description("Duration of the committed punch lunge.")] public float PunchLungeDuration { get; set; } = 0.24f;
	[Property, Range(0f, 2f)] public float PunchRecovery { get; set; } = 0.4f;
	[Property, Range(1f, 100f)] public virtual float PunchDamage { get; set; } = 10f;
	[Property, Range(50f, 1000f)] public float SpawnHeight { get; set; } = 300f;
	[Property, Range(0.1f, 10f)] public float SpawnDuration { get; set; } = 2f;
	[Property, Description("Disabled for enemies deployed directly from a landed dropship.")] public bool DescendOnSpawn { get; set; } = true;
	[Property, Range(0, 100)] public virtual int ExperienceDrop { get; set; } = 1;
	[Property, Group("Hit Reaction"), Range(0f, 1f)] public float HitReactionStrength { get; set; } = 0.6f;
	[Property, Group("Hit Reaction"), Range(0f, 2f), Description("Movement and attack interruption after damage, in seconds. Zero disables hitstun.")] public float HitStaggerDuration { get; set; } = 0f;

	[Sync(SyncFlags.FromHost)] private bool IsDescending { get; set; } = true;
	[Sync(SyncFlags.FromHost)] private Vector3 LandingPosition { get; set; }
	[Sync(SyncFlags.FromHost)] private TimeSince DescentClock { get; set; }
	private float DescentStartTime
	{
		get => Time.Now - DescentClock.Relative;
		set => DescentClock = Time.Now - value;
	}
	[Sync(SyncFlags.FromHost)] public GameEnemyTransport ArrivalTransport { get; set; }
	public bool ArrivalPending => IsDescending;
	public float ArrivalStartTime => DescentStartTime;
	public Vector3 ArrivalLandingPosition => LandingPosition;
	public float ArrivalProgress => ((Time.Now - DescentStartTime) / System.MathF.Max(0.1f, SpawnDuration)).Clamp(0f, 1f);
	private TractorBeamVisual _spawnBeam;
	private GameEnemyFlail _flail;
	private bool _descentVisualsActive;
	private bool _arrivalPrepared;
	private readonly List<ModelRenderer> _waitingRenderers = new();
	private bool _arrivalModelsRestored;
	public bool SpawnInitializationPending { get; private set; }

	[Sync(SyncFlags.FromHost)] private float NextPunchTime { get; set; }
	[Sync(SyncFlags.FromHost)] private bool IsWindingUp { get; set; }
	[Sync(SyncFlags.FromHost)] private float WindupEndTime { get; set; }
	[Sync(SyncFlags.FromHost)] private bool IsLunging { get; set; }
	[Sync(SyncFlags.FromHost)] private float LungeEndTime { get; set; }
	[Sync(SyncFlags.FromHost)] private Vector3 LungeDirection { get; set; }
	[Sync(SyncFlags.FromHost)] private float MovementUnlockTime { get; set; }
	[Sync(SyncFlags.FromHost)] private bool IsTargetInPunchRange { get; set; }
	[Sync(SyncFlags.FromHost)] private float StaggerEndTime { get; set; }
	private const float SpawnBeamDiameter = 130f;
	private const float SpawnBeamExtraHeight = 80f;
	private const float AggroSwitchCooldown = 5f;
	private const float AggroDuration = 5f;
	private const float TargetSelectionInterval = 1f;
	private const float CorpseDuration = 4f;
	private const float DeathLaunchSpeed = 140f;
	private const float DeathLiftSpeed = 90f;
	[Sync(SyncFlags.FromHost)] private Vector3 DeathVelocity { get; set; }
	private readonly EnemyAggro<GamePlayer> _aggro = new(
		switchCooldown: AggroSwitchCooldown,
		duration: AggroDuration,
		isEligible: IsEligibleAggroTarget
	);
	private GameEntity _pursuitTarget;
	private float _nextTargetSelectionTime;
	private Vector3 _pursuitVelocity;
	private NavMeshAgent _navigation;
	private bool _deathPrepared;
	private bool _ragdollAttempted;
	private GameObject _ragdoll;
	private float _corpseRemoveTime;
	protected virtual bool CorpseDestroyedByEffect => false;

	protected override void OnStart()
	{
		base.OnStart();
		SpawnInitializationPending = false;
		var enemyRigidbody = Controller.Body;
		if (!AddCollisionTag(enemyRigidbody, EnemyCollisionTag))
		{
			Log.Error("Game enemy requires physics shapes to assign its collision tag.");
		}

		var burningVisual = GameObject.GetOrAddComponent<BurningVisual>();
		burningVisual.Flags |= ComponentFlags.NotNetworked | ComponentFlags.NotSaved;
		Controller.UseInputControls = false;
		Controller.UseLookControls = false;
		Controller.UseCameraControls = false;
		Controller.RunByDefault = true;
		Controller.Enabled = false;
		Controller.Body.MotionEnabled = false;
		_descentVisualsActive = true;

		if (!Networking.IsHost || IsProxy)
		{
			return;
		}

		if (!_arrivalPrepared && !TryPrepareArrival())
		{
			GameObject.Destroy();
			return;
		}

		_navigation = GameObject.AddComponent<NavMeshAgent>();
		_navigation.Flags |= ComponentFlags.NotNetworked | ComponentFlags.NotSaved;
		_navigation.Height = Controller.BodyHeight;
		_navigation.Radius = Controller.BodyRadius;
		_navigation.MaxSpeed = System.MathF.Max(MoveSpeed, RangedMoveSpeed);
		_navigation.Acceleration = PursuitAcceleration;
		_navigation.UpdatePosition = false;
		_navigation.UpdateRotation = false;
		_navigation.Separation = 0f;
		_navigation.Stop();
	}

	/// <summary>
	/// Host only. Finds the landing spot and starts the descent. Call before network spawning, so clients never see
	/// the enemy without them.
	/// </summary>
	public bool TryPrepareArrival()
	{
		var ground = Scene.Trace
			.FromTo(WorldPosition + Vector3.Up * 64f, WorldPosition - Vector3.Up * 2000f)
			.IgnoreGameObjectHierarchy(GameObject)
			.Run();
		if (!ground.Hit)
		{
			Log.Error("Enemy spawn requires ground beneath its spawn position.");
			return false;
		}

		LandingPosition = ground.EndPosition;
		DescentStartTime = Time.Now;
		IsDescending = DescendOnSpawn;
		WorldPosition = DescendOnSpawn ? LandingPosition + Vector3.Up * SpawnHeight : LandingPosition;
		_arrivalPrepared = true;
		SpawnInitializationPending = Health <= 0f;
		return true;
	}

	public void ScheduleArrival(GameEnemyTransport transport)
	{
		ArrivalTransport = transport;
		DescentStartTime = transport.NextStart;
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if (Health <= 0f)
		{
			UpdateDeath();
			return;
		}

		if (IsDescending)
		{
			var waiting = Time.Now < DescentStartTime;
			if (!_arrivalModelsRestored && _waitingRenderers.Count == 0
				&& (waiting || ArrivalTransport.IsValid()))
			{
				var renderers = GameObject.Components.GetAll<ModelRenderer>(
					FindMode.InSelf | FindMode.InDescendants | FindMode.Enabled | FindMode.Disabled
				);
				_waitingRenderers.AddRange(renderers);
			}

			if (waiting)
			{
				foreach (var renderer in _waitingRenderers)
				{
					if (renderer.IsValid())
					{
						renderer.Enabled = false;
					}
				}

				return;
			}

			foreach (var renderer in _waitingRenderers)
			{
				if (renderer.IsValid())
				{
					renderer.Enabled = true;
				}
			}
			_waitingRenderers.Clear();
			_arrivalModelsRestored = true;

			if (ArrivalTransport.IsValid() && _spawnBeam.IsValid())
			{
				_spawnBeam.GameObject.Destroy();
				_spawnBeam = null;
			}

			if (!ArrivalTransport.IsValid() && !_spawnBeam.IsValid())
			{
				_spawnBeam = TractorBeamVisual.Create(
					scene: Scene,
					height: SpawnHeight + SpawnBeamExtraHeight,
					diameter: SpawnBeamDiameter * WorldScale.x
				);
			}

			SetFlailing(true);
			var progress = ArrivalProgress;
			_flail.Weight = EnemyFlailMotion.Weight(progress);
			// Clients can receive the landing position after the beam appears, so it is applied every frame.
			if (_spawnBeam.IsValid())
			{
				_spawnBeam.Refresh(groundPosition: LandingPosition, progress: progress);
			}
		}
		else if (_descentVisualsActive)
		{
			_descentVisualsActive = false;
			if (_spawnBeam.IsValid())
			{
				_spawnBeam.Depart();
				_spawnBeam = null;
			}

			Controller.Body.MotionEnabled = true;
			Controller.Enabled = true;
			SetFlailing(false);
		}
	}

	private void SetFlailing(bool isFlailing)
	{
		var locomotion = GetComponent<CharacterLocomotion>();
		if (locomotion.IsValid())
		{
			locomotion.IsFalling = isFlailing;
		}

		if (isFlailing && !_flail.IsValid())
		{
			_flail = GameObject.AddComponent<GameEnemyFlail>();
			_flail.Flags |= ComponentFlags.NotNetworked | ComponentFlags.NotSaved;
		}
		else if (!isFlailing && _flail.IsValid())
		{
			_flail.Destroy();
		}
	}

	protected override void OnFixedUpdate()
	{
		if (!Networking.IsHost || IsProxy)
		{
			return;
		}

		Controller.WishVelocity = Vector3.Zero;
		if (IsDescending)
		{
			var progress = ((Time.Now - DescentStartTime) / System.MathF.Max(0.1f, SpawnDuration)).Clamp(0f, 1f);
			var eased = progress * progress * (3f - 2f * progress);
			WorldPosition = LandingPosition + Vector3.Up * SpawnHeight * (1f - eased);
			if (progress >= 1f)
			{
				IsDescending = false;
			}

			return;
		}

		if (Health <= 0f)
		{
			return;
		}

		var gameManager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		if (gameManager != null && gameManager.State != GameState.InProgress)
		{
			CancelAttack();
			MovementUnlockTime = 0f;
			return;
		}

		_aggro.Advance(Time.Now);

		if (Time.Now < StaggerEndTime)
		{
			CancelAttack();
			return;
		}

		UpdatePursuitTarget();
		var distanceSquared = _pursuitTarget.IsValid()
			? (_pursuitTarget.WorldPosition - WorldPosition).LengthSquared
			: float.PositiveInfinity;
		UpdateCombat(target: _pursuitTarget, distanceSquared: distanceSquared);
	}

	/// <summary>Follows aggro first, otherwise periodically picks a nearby player who isn't already swarmed.</summary>
	private void UpdatePursuitTarget()
	{
		if (_aggro.Target.IsValid())
		{
			_pursuitTarget = _aggro.Target;
			// Choose again as soon as aggro ends.
			_nextTargetSelectionTime = 0f;
			return;
		}

		if (IsEligiblePursuitTarget(_pursuitTarget) && Time.Now < _nextTargetSelectionTime)
		{
			return;
		}

		_nextTargetSelectionTime = Time.Now + TargetSelectionInterval;
		_pursuitTarget = SelectPursuitTarget();
	}

	private GameEntity SelectPursuitTarget()
	{
		var pursuerCounts = new Dictionary<GameEntity, int>();
		foreach (var enemy in Scene.GetAllComponents<GameEnemy>())
		{
			if (enemy == this || enemy.Health <= 0f || !enemy._pursuitTarget.IsValid())
			{
				continue;
			}

			var count = pursuerCounts.GetValueOrDefault(enemy._pursuitTarget);
			pursuerCounts[enemy._pursuitTarget] = count + 1;
		}

		GameEntity bestTarget = null;
		var bestScore = float.PositiveInfinity;
		foreach (var candidate in Scene.GetAllComponents<GameEntity>())
		{
			if (!IsEligiblePursuitTarget(candidate))
			{
				continue;
			}

			var distance = (candidate.WorldPosition - WorldPosition).Length;
			var otherPursuers = pursuerCounts.GetValueOrDefault(candidate);
			var score = EnemyTargetScore.Calculate(distance: distance, otherPursuers: otherPursuers);
			if (score < bestScore)
			{
				bestTarget = candidate;
				bestScore = score;
			}
		}

		return bestTarget;
	}

	private static bool IsEligiblePursuitTarget(GameEntity target)
	{
		return target.IsValid() && target.Active && target.Health > 0f && target.CanBeTargetedByEnemies;
	}

	protected virtual void UpdateCombat(GameEntity target, float distanceSquared)
	{
		IsTargetInPunchRange = target != null && PunchRange > 0f
			&& distanceSquared <= PunchRange * PunchRange;

		if (IsWindingUp)
		{
			StopAttackMovement();
			var targetDirection = target.IsValid()
				? (target.WorldPosition - WorldPosition).WithZ(0f)
				: Vector3.Zero;
			var hasTargetDirection = targetDirection.LengthSquared > 0.001f;
			if (Time.Now < WindupEndTime)
			{
				if (hasTargetDirection)
				{
					UpdatePursuitFacing(direction: targetDirection);
				}

				return;
			}

			// Aim as late as possible so walking past an enemy does not dodge its punch.
			if (hasTargetDirection)
			{
				LungeDirection = targetDirection.Normal;
			}

			IsWindingUp = false;
			IsLunging = true;
			var lungeDuration = System.MathF.Max(0.05f, PunchLungeDuration);
			LungeEndTime = Time.Now + lungeDuration;
			NextPunchTime = Time.Now + System.MathF.Max(0.1f, PunchInterval);
			PlayAttackAnimation();
		}

		if (IsLunging)
		{
			if (Time.Now >= LungeEndTime)
			{
				IsLunging = false;
				MovementUnlockTime = Time.Now + System.MathF.Max(0f, PunchRecovery);
				StopAttackMovement();
				Punch<GameEntity>(
					controller: Controller,
					range: PunchHitRange,
					damage: PunchDamage,
					canHit: candidate => candidate.CanBeTargetedByEnemies
				);
				return;
			}

			ApplyLungeMovement();
			return;
		}

		if (Time.Now < MovementUnlockTime)
		{
			StopAttackMovement();
			return;
		}

		if (target == null)
		{
			StopAttackMovement();
			return;
		}

		var offset = target.WorldPosition - WorldPosition;
		var direction = new Vector3(offset.x, offset.y, 0f);
		if (direction.LengthSquared > 0.001f)
		{
			UpdatePursuitFacing(direction: direction);
		}

		if (IsTargetInPunchRange)
		{
			StopAttackMovement();
			if (Time.Now >= NextPunchTime)
			{
				LungeDirection = Controller.EyeAngles.ToRotation().Forward.WithZ(0f).Normal;
				IsWindingUp = true;
				WindupEndTime = Time.Now + System.MathF.Max(0f, PunchWindup);
			}

			return;
		}

		var stoppingDistance = Controller.BodyRadius + target.EnemyTargetRadius;
		if (direction.LengthSquared <= stoppingDistance * stoppingDistance)
		{
			StopAttackMovement();
			return;
		}

		var pursuitVelocity = GetPursuitVelocity(
			target: target,
			maximumSpeed: MoveSpeed
		);
		if (pursuitVelocity.LengthSquared > 0.001f)
		{
			UpdatePursuitFacing(direction: pursuitVelocity);
			SetPursuitMovement(velocity: pursuitVelocity, maximumSpeed: MoveSpeed);
		}
		else
		{
			StopAttackMovement();
		}
	}

	internal void SetAggroTarget(GamePlayer player)
	{
		if (!Networking.IsHost || IsProxy)
		{
			Log.Error("Enemy aggro targets must be set on the host.");
			return;
		}

		if (!IsEligibleAggroTarget(player))
		{
			return;
		}

		_aggro.RecordHit(player, Time.Now);
	}

	private static bool IsEligibleAggroTarget(GamePlayer player)
	{
		return player.IsValid() && player.Active && !player.IsDead
			&& player.Controller.IsValid() && player.Controller.Active;
	}

	protected void UpdatePursuitFacing(Vector3 direction)
	{
		var currentRotation = Controller.EyeAngles.ToRotation();
		var targetRotation = Rotation.LookAt(direction);
		var turnSpeed = System.MathF.Max(0.1f, PursuitTurnSpeed);
		var blend = 1f - System.MathF.Exp(-turnSpeed * Time.Delta);
		var rotation = Rotation.Lerp(
			a: currentRotation,
			b: targetRotation,
			frac: blend
		);
		Controller.EyeAngles = rotation.Angles();
	}

	protected void SetPursuitMovement(Vector3 velocity, float maximumSpeed)
	{
		var separation = GetSeparationVelocity();
		var desiredVelocity = velocity + separation;
		var speedLimit = System.MathF.Max(0f, maximumSpeed);
		if (desiredVelocity.LengthSquared > speedLimit * speedLimit)
		{
			desiredVelocity = desiredVelocity.Normal * speedLimit;
		}

		var velocityChange = desiredVelocity - _pursuitVelocity;
		var maximumChange = System.MathF.Max(1f, PursuitAcceleration) * Time.Delta;
		if (velocityChange.LengthSquared > maximumChange * maximumChange)
		{
			velocityChange = velocityChange.Normal * maximumChange;
		}

		_pursuitVelocity += velocityChange;
		Controller.WishVelocity = _pursuitVelocity * MovementMultiplier;
	}

	protected Vector3 GetPursuitVelocity(GameEntity target, float maximumSpeed)
	{
		var offset = (target.WorldPosition - WorldPosition).WithZ(0f);
		var speedLimit = System.MathF.Max(0f, maximumSpeed);
		var fallback = offset.LengthSquared > 0.001f
			? offset.Normal * speedLimit
			: Vector3.Zero;
		if (!_navigation.IsValid() || !Scene.NavMesh.IsEnabled)
		{
			return fallback;
		}

		_navigation.MaxSpeed = speedLimit;
		_navigation.Acceleration = System.MathF.Max(1f, PursuitAcceleration);
		_navigation.SetAgentPosition(WorldPosition);
		_navigation.Velocity = Controller.Body.IsValid()
			? Controller.Body.Velocity.WithZ(0f)
			: Vector3.Zero;
		_navigation.MoveTo(target.WorldPosition);
		var navigationVelocity = _navigation.WishVelocity.WithZ(0f);
		if (navigationVelocity.LengthSquared > speedLimit * speedLimit)
		{
			navigationVelocity = navigationVelocity.Normal * speedLimit;
		}

		return navigationVelocity.LengthSquared > 0.001f
			? navigationVelocity
			: fallback;
	}

	private Vector3 GetSeparationVelocity()
	{
		var separation = Vector3.Zero;
		var speedLimit = System.MathF.Max(0f, SeparationSpeed);
		foreach (var other in Scene.GetAllComponents<GameEnemy>())
		{
			if (other == this || other.Health <= 0f || other.IsDescending || !other.Controller.IsValid())
			{
				continue;
			}

			var offset = (WorldPosition - other.WorldPosition).WithZ(0f);
			var distanceSquared = offset.LengthSquared;
			var bodySpacing = Controller.BodyRadius + other.Controller.BodyRadius;
			var radius = System.MathF.Max(SeparationRadius, bodySpacing);
			if (distanceSquared >= radius * radius)
			{
				continue;
			}

			if (distanceSquared <= 0.001f)
			{
				// Choose opposite directions for coincident pairs instead of normalizing zero.
				var side = GameObject.Id.CompareTo(other.GameObject.Id) < 0 ? -1f : 1f;
				separation += Vector3.Left * side * speedLimit;
				continue;
			}

			var proximity = 1f - distanceSquared / (radius * radius);
			separation += offset.Normal * (proximity * speedLimit);
		}

		if (separation.LengthSquared > speedLimit * speedLimit)
		{
			separation = separation.Normal * speedLimit;
		}

		return separation;
	}

	private void ApplyLungeMovement()
	{
		Controller.EyeAngles = Rotation.LookAt(LungeDirection).Angles();
		var lungeDistance = System.MathF.Max(0f, PunchLungeDistance);
		var lungeDuration = System.MathF.Max(0.05f, PunchLungeDuration);
		Controller.WishVelocity = LungeDirection * (lungeDistance / lungeDuration);
	}

	protected void StopAttackMovement()
	{
		StopPursuitNavigation();
		_pursuitVelocity = Vector3.Zero;
		Controller.WishVelocity = Vector3.Zero;
		if (Controller.Body.IsValid())
		{
			var velocity = Controller.Body.Velocity;
			Controller.Body.Velocity = new Vector3(0f, 0f, velocity.z);
		}
	}

	protected void StopPursuitNavigation()
	{
		if (_navigation.IsValid())
		{
			_navigation.Stop();
		}
	}

	protected virtual void CancelAttack()
	{
		var locomotion = GetComponent<CharacterLocomotion>();
		if (locomotion.IsValid() && locomotion.IsPlayingAttack)
		{
			StopAttackAnimation();
		}

		IsWindingUp = false;
		IsLunging = false;
		IsTargetInPunchRange = false;
		StopAttackMovement();
	}

	protected override void OnDamaged(Vector3 hitDirection)
	{
		if (Health <= 0f)
		{
			// A corpse with an area effect must stay near the effect's fixed origin.
			if (!CorpseDestroyedByEffect)
			{
				var push = hitDirection.WithZ(0f).Normal * DeathLaunchSpeed;
				DeathVelocity = Controller.Velocity.WithZ(0f) + push + Vector3.Up * DeathLiftSpeed;
			}

			return;
		}

		if (IsDescending)
		{
			return;
		}

		if (HitStaggerDuration > 0f)
		{
			CancelAttack();
			StaggerEndTime = Time.Now + HitStaggerDuration;
			MovementUnlockTime = System.MathF.Max(MovementUnlockTime, StaggerEndTime);
			NextPunchTime = System.MathF.Max(NextPunchTime, StaggerEndTime);
		}

		PlayHitReaction(hitDirection);
	}

	protected override void OnHealthDamaged(Vector3 hitDirection, bool isKill)
	{
		// Damage over time has no direction; only its killing tick sprays blood.
		if (isKill || !hitDirection.IsNearZeroLength)
		{
			ShowBloodSplatter(hitDirection: hitDirection, isKill: isKill);
		}
	}

	[Rpc.Broadcast(NetFlags.HostOnly | NetFlags.Unreliable)]
	private void ShowBloodSplatter(Vector3 hitDirection, bool isKill)
	{
		GameSounds.Play(path: isKill ? GameSounds.EnemyDeath : GameSounds.EnemyHit, position: WorldPosition);
		var bodyHeight = Controller.IsValid() ? Controller.BodyHeight : 72f;
		var blood = Scene.GetSystem<GameBloodSplatterSystem>();
		blood.Splatter(
			position: WorldPosition + Vector3.Up * bodyHeight * 0.6f,
			direction: hitDirection,
			scale: (bodyHeight / 72f).Clamp(0.6f, 3f),
			isKill: isKill
		);
	}

	[Rpc.Broadcast(NetFlags.HostOnly)]
	private void PlayHitReaction(Vector3 hitDirection)
	{
		var renderer = Controller.Renderer;
		if (!renderer.IsValid())
		{
			Log.Error("Enemy requires an animated renderer for hit reactions.");
			return;
		}

		var bone = renderer.GetClosestBone(WorldPosition + Vector3.Up * 48f);
		renderer.Set("hit_bone", bone.Index);
		renderer.Set("hit_offset", Vector3.Zero);
		renderer.Set("hit_direction", hitDirection.LengthSquared > 0.001f
			? hitDirection.Normal : -Controller.EyeAngles.ToRotation().Forward);
		renderer.Set("hit_strength", HitReactionStrength);
		renderer.Set("hit", true);
	}

	protected override void OnHealthDepleted()
	{
		BeginDeath(dropExperience: true);
	}

	protected void BeginDeath(bool dropExperience)
	{
		CancelAttack();
		_corpseRemoveTime = Time.Now + CorpseDuration;
		if (dropExperience && ExperienceDrop > 0)
		{
			GameExperienceOrb.Spawn(
				scene: Scene,
				position: WorldPosition,
				amount: ExperienceDrop
			);
		}

		RestoreMaterials();
		PrepareDeath();
		ConfigureCorpse(corpse: GameObject);
	}

	private void PrepareDeath()
	{
		if (_deathPrepared)
		{
			return;
		}

		_deathPrepared = true;
		var locomotion = GetComponent<CharacterLocomotion>();
		if (locomotion.IsValid())
		{
			locomotion.Enabled = false;
		}

		if (!Controller.IsValid())
		{
			Log.Error("Enemy death requires a player controller.");
			return;
		}

		Controller.Enabled = false;
		if (Controller.Body.IsValid())
		{
			Controller.Body.MotionEnabled = false;
		}

		if (Controller.ColliderObject.IsValid())
		{
			Controller.ColliderObject.Enabled = false;
		}

		// The hitbox outlives the hidden model, so it would keep stopping bullets where the enemy died.
		foreach (var hitbox in GetComponentsInChildren<ManualHitbox>())
		{
			hitbox.Enabled = false;
		}
	}

	private void UpdateDeath()
	{
		PrepareDeath();
		if (!_ragdollAttempted)
		{
			TryCreateRagdoll();
		}

		if (Networking.IsHost && !IsProxy && !CorpseDestroyedByEffect && Time.Now >= _corpseRemoveTime)
		{
			GameObject.Destroy();
		}
	}

	/// <summary>
	/// Replaces the animated body with a ragdoll owned by this peer. Rigidbodies on a proxy are not
	/// simulated, so the ragdoll is a separate local object rather than part of the networked enemy.
	/// </summary>
	private void TryCreateRagdoll()
	{
		var renderer = Controller?.Renderer;
		if (!renderer.IsValid())
		{
			_ragdollAttempted = true;
			Log.Error("Enemy death requires an animated renderer.");
			return;
		}

		// The pose is unavailable until the scene model exists, so retry on the next frame.
		if (!renderer.SceneModel.IsValid())
		{
			return;
		}

		_ragdollAttempted = true;
		_ragdoll = Scene.CreateObject();
		_ragdoll.Name = "Enemy Ragdoll";
		_ragdoll.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		_ragdoll.WorldTransform = renderer.WorldTransform;

		var ragdollRenderer = _ragdoll.AddComponent<SkinnedModelRenderer>();
		ragdollRenderer.Model = renderer.Model;
		ragdollRenderer.MaterialGroup = renderer.MaterialGroup;
		ragdollRenderer.BodyGroups = renderer.BodyGroups;
		ragdollRenderer.Tint = renderer.Tint;
		ragdollRenderer.UseAnimGraph = false;

		var modelPhysics = _ragdoll.AddComponent<ModelPhysics>(startEnabled: false);
		modelPhysics.Model = renderer.Model;
		modelPhysics.Renderer = ragdollRenderer;
		modelPhysics.Enabled = true;
		modelPhysics.CopyBonesFrom(renderer, true);

		var ragdollCollision = _ragdoll.AddComponent<GameEnemyRagdollCollision>();
		if (!ragdollCollision.ApplyCollisionTags())
		{
			_ragdoll.Destroy();
			Log.Error($"Enemy model '{renderer.Model?.ResourcePath}' cannot ragdoll without physics shapes.");
			return;
		}

		foreach (var body in modelPhysics.Bodies)
		{
			body.Component.Velocity = DeathVelocity;
		}

		_ragdoll.AddComponent<GameBloodiedModel>().Amount = 1f;
		renderer.Enabled = false;
	}

	protected virtual void ConfigureCorpse(GameObject corpse)
	{
	}

	[Rpc.Broadcast(NetFlags.HostOnly)]
	protected void PlayAttackAnimation()
	{
		var locomotion = GetComponent<CharacterLocomotion>();
		if (!locomotion.IsValid())
		{
			Log.Error("Enemy attacks require character locomotion.");
			return;
		}

		locomotion.PlayAttack();
	}

	[Rpc.Broadcast(NetFlags.HostOnly)]
	private void StopAttackAnimation()
	{
		var locomotion = GetComponent<CharacterLocomotion>();
		if (!locomotion.IsValid())
		{
			Log.Error("Cancelling enemy attacks requires character locomotion.");
			return;
		}

		locomotion.CancelAttack();
	}

	protected override void OnDisabled()
	{
		base.OnDisabled();
		if (_ragdoll.IsValid())
		{
			_ragdoll.Destroy();
		}

		if (_spawnBeam.IsValid())
		{
			_spawnBeam.GameObject.Destroy();
		}

		if (Networking.IsHost && !IsProxy && Controller.IsValid())
		{
			CancelAttack();
			MovementUnlockTime = 0f;
		}
	}
}

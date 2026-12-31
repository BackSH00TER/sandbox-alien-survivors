using Sandbox;

public enum MinibossAbilityPhase
{
	Ready,
	Windup,
	Charging,
	Teleporting,
	Burrowing,
	Emerging,
	Extracting,
	Lifting,
	Regenerating,
	Returning,
	Recovery
}

/// <summary>Opt-in, host-owned miniboss behaviors on the existing enemy body.</summary>
public sealed class GameMinibossAbility : Component
{
	[Property, Sync(SyncFlags.FromHost)] public MinibossAttackKind Kind { get; set; }
	[Sync(SyncFlags.FromHost)] public MinibossAbilityPhase Phase { get; private set; }
	[Sync(SyncFlags.FromHost)] public Vector3 Origin { get; private set; }
	[Sync(SyncFlags.FromHost)] public Vector3 Destination { get; private set; }
	[Sync(SyncFlags.FromHost)] private Vector3 LockedTarget { get; set; }
	[Sync(SyncFlags.FromHost)] public float PhaseStartedAt { get; private set; }
	[Sync(SyncFlags.FromHost)] public float PhaseEndsAt { get; private set; }
	[Sync(SyncFlags.FromHost)] public int TeleportsUsed { get; private set; }
	[Sync(SyncFlags.FromHost)] public bool ExtractionUsed { get; private set; }
	[Sync(SyncFlags.FromHost)] public float ExtractionDamage { get; private set; }
	[Sync(SyncFlags.FromHost)] public float InterruptDamage { get; private set; }
	[Sync(SyncFlags.FromHost)] public bool ArmorBroken { get; private set; }
	[Sync(SyncFlags.FromHost)] private float NextAttackAt { get; set; }
	[Sync(SyncFlags.FromHost)] private int InitialArmor { get; set; }
	[Sync(SyncFlags.FromHost)] private bool MotionFrozen { get; set; }
	[Sync(SyncFlags.FromHost)] private bool PreviousMotion { get; set; }
	[Sync(SyncFlags.FromHost)] private NetList<System.Guid> HitPlayers { get; set; } = new();
	public bool IsHidden => Active && Phase is MinibossAbilityPhase.Burrowing or MinibossAbilityPhase.Regenerating;
	private GameEnemy _enemy;
	private GameObject _visual;
	private LineRenderer _marker;
	private LineRenderer _trail;
	private LineRenderer _shield;
	private TractorBeamVisual _beam;
	private readonly List<(SkinnedModelRenderer Renderer, bool Enabled)> _renderers = new();

	protected override void OnStart()
	{
		_enemy = GetComponent<GameEnemy>();
		if (!_enemy.IsValid() || Kind < MinibossAttackKind.ArmoredBruiser || !System.Enum.IsDefined(Kind))
		{
			Log.Error("Miniboss abilities require a supported roster kind and an enemy body.");
			Enabled = false;
			return;
		}

		if (Networking.IsHost && !IsProxy)
		{
			InitialArmor = _enemy.Armor;
			NextAttackAt = Time.Now + 2f;
		}

		foreach (var renderer in GameObject.GetComponentsInChildren<SkinnedModelRenderer>())
		{
			_renderers.Add((renderer, renderer.Enabled));
			renderer.Tint = Tint();
		}

		_visual = new GameObject(
			parent: GameObject,
			enabled: true,
			name: "Miniboss Ability Warning"
		);
		_visual.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		_marker = CreateLine(points: 65, color: Tint());
		_trail = CreateLine(points: 2, color: Tint());
		var shieldColor = new Color(
			0.2f,
			0.6f,
			1f
		);
		_shield = CreateLine(points: 33, color: shieldColor);
	}

	private Color Tint()
	{
		return Kind switch
		{
			MinibossAttackKind.ArmoredBruiser => new Color(
				1f,
				0.7f,
				0.15f
			),
			MinibossAttackKind.TeleportHunter => new Color(
				0.75f,
				0.3f,
				1f
			),
			MinibossAttackKind.Extraction => new Color(
				0.2f,
				1f,
				0.45f
			),
			MinibossAttackKind.Burrower => new Color(
				1f,
				0.3f,
				0.1f
			),
			_ => new Color(
				0.2f,
				0.6f,
				1f
			)
		};
	}

	private LineRenderer CreateLine(int points, Color color)
	{
		var line = _visual.AddComponent<LineRenderer>();
		line.UseVectorPoints = true;
		line.VectorPoints = new List<Vector3>();
		for (var i = 0; i < points; i++)
		{
			line.VectorPoints.Add(Vector3.Zero);
		}

		line.Color = color;
		line.Width = 4f;
		line.Lighting = false;
		line.CastShadows = false;
		line.Opaque = false;
		line.Additive = true;
		return line;
	}

	internal bool TryAttack(Component target)
	{
		if (!Networking.IsHost || IsProxy)
		{
			Log.Error("Miniboss abilities must run on the host.");
			return false;
		}

		if (Phase != MinibossAbilityPhase.Ready)
		{
			Advance();
			return true;
		}

		if (Time.Now < NextAttackAt || !target.IsValid())
		{
			return false;
		}

		var player = target.GetComponent<GamePlayer>();
		if (!player.IsValid() || player.IsDead || !player.Active)
		{
			return false;
		}

		var offset = player.WorldPosition - WorldPosition;
		if (offset.LengthSquared > MinibossAttackRules.CastRange * MinibossAttackRules.CastRange)
		{
			return false;
		}

		var healthFraction = _enemy.Health / _enemy.MaxHealth;
		if (Kind == MinibossAttackKind.TeleportHunter)
		{
			if (!MinibossAttackRules.ShouldTeleport(healthFraction, TeleportsUsed))
			{
				return false;
			}

			if (!FindDestination(player.WorldPosition, out var destination))
			{
				NextAttackAt = Time.Now + 5f;
				Log.Warning("Teleport hunter could not find nearby reachable, clear ground; it will retry.");
				return false;
			}

			TeleportsUsed++;
			Origin = WorldPosition;
			Destination = destination;
			LockedTarget = player.WorldPosition;
			Begin(phase: MinibossAbilityPhase.Teleporting, seconds: 1f);
			return true;
		}

		if (Kind == MinibossAttackKind.Extraction)
		{
			if (ExtractionUsed || healthFraction > MinibossAttackRules.ExtractionTriggerFraction)
			{
				return false;
			}

			var clearance = WorldTrace().Sphere(
				radius: _enemy.Controller.BodyRadius,
				from: WorldPosition + Vector3.Up * 36f,
				to: WorldPosition + Vector3.Up * 220f
			).Run();
			if (clearance.Hit || clearance.StartedSolid)
			{
				NextAttackAt = Time.Now + 5f;
				Log.Warning("Extraction miniboss needs clear overhead space; it will retry without healing.");
				return false;
			}

			ExtractionUsed = true;
			ExtractionDamage = 0f;
			var players = Scene.GetAllComponents<GamePlayer>().Count(item => item.Active && !item.IsDead);
			InterruptDamage = MinibossAttackRules.ExtractionInterruptDamage(System.Math.Max(1, players));
			Origin = WorldPosition;
			Destination = Origin;
			Begin(phase: MinibossAbilityPhase.Extracting, seconds: 2f);
			return true;
		}

		Origin = WorldPosition;
		Destination = player.WorldPosition;
		if (Kind == MinibossAttackKind.Burrower)
		{
			if (!FindBurrowDestination(Destination, out var landing))
			{
				NextAttackAt = Time.Now + 5f;
				Log.Warning("Burrower could not find a reachable emergence point; it will retry.");
				return false;
			}

			Destination = landing;
		}
		else
		{
			var direction = offset.WithZ(0f).Normal;
			if (direction.LengthSquared < 0.001f)
			{
				direction = _enemy.Controller.EyeAngles.ToRotation().Forward.WithZ(0f).Normal;
			}

			var distance = System.MathF.Min(320f, offset.WithZ(0f).Length + 40f);
			var end = Origin + direction * distance;
			if (!FindBurrowDestination(end, out var landing))
			{
				NextAttackAt = Time.Now + 2f;
				return false;
			}

			var trace = WorldTrace().Sphere(
				radius: _enemy.Controller.BodyRadius,
				from: Origin + Vector3.Up * 36f,
				to: landing + Vector3.Up * 36f
			).Run();
			Destination = trace.Hit ? trace.EndPosition - Vector3.Up * 36f : landing;
			if ((Destination - Origin).Length < 24f || trace.StartedSolid)
			{
				NextAttackAt = Time.Now + 2f;
				return false;
			}

			_enemy.Controller.EyeAngles = Rotation.LookAt(direction).Angles();
		}

		Begin(phase: MinibossAbilityPhase.Windup, seconds: 1f);
		return true;
	}

	private SceneTrace WorldTrace()
	{
		var trace = Scene.Trace.IgnoreGameObjectHierarchy(GameObject);
		foreach (var entity in Scene.GetAllComponents<GameEntity>())
		{
			trace = trace.IgnoreGameObjectHierarchy(entity.GameObject);
		}

		return trace;
	}

	private bool FindDestination(Vector3 target, out Vector3 destination)
	{
		var away = (WorldPosition - target).WithZ(0f).Normal;
		if (away.LengthSquared < 0.001f)
		{
			away = Vector3.Forward;
		}

		foreach (var yaw in new[] { 70f, -70f, 140f, -140f, 0f })
		{
			var direction = Rotation.FromYaw(yaw) * away;
			var candidate = WorldPosition + direction * 180f;
			if (FindBurrowDestination(candidate, out destination)
				&& (destination - WorldPosition).Length >= 90f
				&& (destination - target).Length <= MinibossAttackRules.CastRange)
			{
				return true;
			}
		}

		destination = default;
		return false;
	}

	private bool FindBurrowDestination(Vector3 target, out Vector3 destination)
	{
		destination = default;
		if (!Scene.NavMesh.IsEnabled)
		{
			return false;
		}

		var path = Scene.NavMesh.CalculatePath(new Sandbox.Navigation.CalculatePathRequest
		{
			Start = WorldPosition,
			Target = target
		});
		if (path.Status != Sandbox.Navigation.NavMeshPathStatus.Complete || path.Points.Count == 0)
		{
			return false;
		}

		var point = path.Points[^1].Position;
		var travelDistance = 0f;
		for (var i = 1; i < path.Points.Count; i++)
		{
			travelDistance += (path.Points[i].Position - path.Points[i - 1].Position).Length;
		}

		if ((point - target).Length > 32f || travelDistance > 500f
			|| System.MathF.Abs(point.z - WorldPosition.z) > 24f)
		{
			return false;
		}

		var occupied = WorldTrace().Sphere(
			radius: _enemy.Controller.BodyRadius,
			from: point + Vector3.Up * 36f,
			to: point + Vector3.Up * 37f
		).Run();
		if (occupied.Hit || occupied.StartedSolid)
		{
			return false;
		}

		destination = point;
		return true;
	}

	private void Begin(MinibossAbilityPhase phase, float seconds)
	{
		if (!MotionFrozen && _enemy.Controller.Body.IsValid())
		{
			PreviousMotion = _enemy.Controller.Body.MotionEnabled;
			_enemy.Controller.Body.MotionEnabled = false;
			MotionFrozen = true;
		}

		Phase = phase;
		PhaseStartedAt = Time.Now;
		PhaseEndsAt = Time.Now + seconds;
	}

	private float Progress()
	{
		return ((Time.Now - PhaseStartedAt) / System.MathF.Max(0.01f, PhaseEndsAt - PhaseStartedAt)).Clamp(0f, 1f);
	}

	private void Advance()
	{
		var progress = Progress();
		if (Phase == MinibossAbilityPhase.Charging)
		{
			var next = Origin + (Destination - Origin) * progress;
			var trace = WorldTrace().Sphere(
				radius: _enemy.Controller.BodyRadius,
				from: WorldPosition + Vector3.Up * 36f,
				to: next + Vector3.Up * 36f
			).Run();
			if (trace.Hit || trace.StartedSolid)
			{
				Recover(seconds: 1.5f);
				return;
			}

			var ground = WorldTrace().FromTo(
				from: next + Vector3.Up * 24f,
				to: next - Vector3.Up * 48f
			).Run();
			if (!ground.Hit || ground.StartedSolid || System.MathF.Abs(ground.EndPosition.z - next.z) > 24f)
			{
				Recover(seconds: 1.5f);
				return;
			}

			DamageCharge(from: WorldPosition, to: next);
			WorldPosition = next;
		}
		else if (Phase == MinibossAbilityPhase.Burrowing)
		{
			WorldPosition = Origin + (Destination - Origin) * progress;
		}
		else if (Phase == MinibossAbilityPhase.Lifting)
		{
			WorldPosition = Origin + Vector3.Up * (180f * progress);
		}
		else if (Phase == MinibossAbilityPhase.Returning)
		{
			WorldPosition = Origin + Vector3.Up * (180f * (1f - progress));
		}

		if (Time.Now < PhaseEndsAt)
		{
			return;
		}

		switch (Phase)
		{
			case MinibossAbilityPhase.Windup:
				HitPlayers.Clear();
				if (Kind == MinibossAttackKind.Burrower)
				{
					Begin(phase: MinibossAbilityPhase.Burrowing, seconds: 1.2f);
				}
				else
				{
					Begin(phase: MinibossAbilityPhase.Charging, seconds: 0.8f);
				}
				break;
			case MinibossAbilityPhase.Teleporting:
				TeleportTo(position: Destination);
				var direction = (LockedTarget - Destination).WithZ(0f).Normal;
				GameWeaponProjectile.SpawnEnemy(
					shooter: _enemy,
					position: Destination,
					direction: direction,
					damage: 8f,
					speed: 240f,
					radius: 6f,
					range: 420f
				);
				Recover(seconds: 1f);
				break;
			case MinibossAbilityPhase.Burrowing:
				WorldPosition = Destination;
				Begin(phase: MinibossAbilityPhase.Emerging, seconds: 0.8f);
				break;
			case MinibossAbilityPhase.Emerging:
				DamageCharge(from: Destination, to: Destination);
				Recover(seconds: 1.2f);
				break;
			case MinibossAbilityPhase.Charging:
				Recover(seconds: 1.5f);
				break;
			case MinibossAbilityPhase.Extracting:
				Begin(phase: MinibossAbilityPhase.Lifting, seconds: 1f);
				break;
			case MinibossAbilityPhase.Lifting:
				WorldPosition = Origin + Vector3.Up * 180f;
				Begin(phase: MinibossAbilityPhase.Regenerating, seconds: 1.5f);
				break;
			case MinibossAbilityPhase.Regenerating:
				_enemy.RestoreHealth(_enemy.MaxHealth * MinibossAttackRules.ExtractionHealFraction);
				Begin(phase: MinibossAbilityPhase.Returning, seconds: 0.8f);
				break;
			case MinibossAbilityPhase.Returning:
				TeleportTo(position: Origin);
				Recover(seconds: 1.5f);
				break;
			case MinibossAbilityPhase.Recovery:
				Phase = MinibossAbilityPhase.Ready;
				RestoreMotion();
				break;
		}
	}

	private void DamageCharge(Vector3 from, Vector3 to)
	{
		var segment = (to - from).WithZ(0f);
		var world = WorldTrace();
		foreach (var player in Scene.GetAllComponents<GamePlayer>().ToArray())
		{
			if (!player.Active || player.IsDead || !player.CanTakeDamage || !player.Controller.IsValid()
				|| HitPlayers.Contains(player.GameObject.Id))
			{
				continue;
			}

			var offset = player.WorldPosition - from;
			var projection = segment.LengthSquared > 0.001f
				? (Vector3.Dot(offset, segment) / segment.LengthSquared).Clamp(0f, 1f) : 0f;
			var closest = from + segment * projection;
			var radius = (Kind == MinibossAttackKind.Burrower ? 70f : 28f) + player.Controller.BodyRadius;
			var separation = player.WorldPosition - closest;
			if (separation.WithZ(0f).LengthSquared > radius * radius || System.MathF.Abs(separation.z) > 36f)
			{
				continue;
			}

			var trace = world.FromTo(
				from: closest + Vector3.Up * 36f,
				to: player.WorldPosition + Vector3.Up * 36f
			).Run();
			if (trace.Hit || trace.StartedSolid)
			{
				continue;
			}

			HitPlayers.Add(player.GameObject.Id);
			player.TakeDamage(
				amount: 16f,
				hitDirection: separation.LengthSquared > 0.001f ? separation.Normal : Vector3.Up,
				type: GameDamageType.Physical,
				attacker: _enemy
			);
		}
	}

	internal bool BlocksDamage(GameEntity attacker, GameDamageType type)
	{
		if (Kind != MinibossAttackKind.ShieldBearer || Phase != MinibossAbilityPhase.Ready
			|| !attacker.IsValid() || !_enemy.Controller.IsValid())
		{
			return false;
		}

		var direction = (attacker.WorldPosition - WorldPosition).WithZ(0f).Normal;
		var facing = _enemy.Controller.EyeAngles.ToRotation().Forward.WithZ(0f).Normal;
		var dot = Vector3.Dot(direction, facing);
		return MinibossAttackRules.ShieldBlocks(
			facingDot: dot,
			damageType: type,
			isRaised: true
		);
	}

	internal void DamageApplied(float healthDamage, int armorSpent)
	{
		if (Kind == MinibossAttackKind.ArmoredBruiser && !ArmorBroken && InitialArmor > 0
			&& armorSpent > 0 && _enemy.Armor == 0)
		{
			ArmorBroken = true;
			Recover(seconds: 1.5f);
		}

		if (Phase is MinibossAbilityPhase.Extracting or MinibossAbilityPhase.Lifting)
		{
			ExtractionDamage += healthDamage;
			if (ExtractionDamage >= InterruptDamage)
			{
				TeleportTo(position: Origin);
				Recover(seconds: 1.5f);
			}
		}
	}

	private void Recover(float seconds)
	{
		NextAttackAt = Time.Now + seconds + 5f;
		Begin(phase: MinibossAbilityPhase.Recovery, seconds: seconds);
	}

	private void TeleportTo(Vector3 position)
	{
		WorldPosition = position;
		GameObject.Network.ClearInterpolation();
		if (_enemy.Controller.Body.IsValid())
		{
			_enemy.Controller.Body.Velocity = Vector3.Zero;
		}
	}

	internal void Cancel(bool force = false)
	{
		if (!Networking.IsHost || IsProxy)
		{
			return;
		}

		var manager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		force |= !_enemy.IsValid() || _enemy.Health <= 0f || !_enemy.Active
			|| (manager.IsValid() && manager.State != GameState.InProgress);
		// Extraction has a cumulative damage interrupt, not a one-bullet stagger interrupt.
		if (!force && Phase is MinibossAbilityPhase.Extracting or MinibossAbilityPhase.Lifting
			or MinibossAbilityPhase.Regenerating or MinibossAbilityPhase.Returning)
		{
			return;
		}

		if (Phase is MinibossAbilityPhase.Ready or MinibossAbilityPhase.Recovery && !force)
		{
			return;
		}

		if (Phase is MinibossAbilityPhase.Burrowing or MinibossAbilityPhase.Emerging
			or MinibossAbilityPhase.Lifting or MinibossAbilityPhase.Regenerating or MinibossAbilityPhase.Returning)
		{
			TeleportTo(position: Origin);
		}

		Phase = MinibossAbilityPhase.Ready;
		NextAttackAt = System.MathF.Max(NextAttackAt, Time.Now + 5f);
		RestoreMotion();
	}

	private void RestoreMotion()
	{
		if (MotionFrozen && _enemy.IsValid() && _enemy.Controller.IsValid() && _enemy.Controller.Body.IsValid())
		{
			_enemy.Controller.Body.MotionEnabled = PreviousMotion;
		}

		MotionFrozen = false;
	}

	protected override void OnFixedUpdate()
	{
		if (!Networking.IsHost || IsProxy || Phase == MinibossAbilityPhase.Ready)
		{
			return;
		}

		var manager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		if (!_enemy.IsValid() || !_enemy.Active || _enemy.Health <= 0f
			|| (manager.IsValid() && manager.State != GameState.InProgress))
		{
			Cancel(force: true);
		}
	}

	protected override void OnUpdate()
	{
		if (!_enemy.IsValid() || !_visual.IsValid())
		{
			return;
		}

		var manager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		var visible = _enemy.Active && _enemy.Health > 0f
			&& (!manager.IsValid() || manager.State == GameState.InProgress);
		_visual.Enabled = visible;
		foreach (var entry in _renderers)
		{
			if (entry.Renderer.IsValid())
			{
				entry.Renderer.Enabled = entry.Enabled && !IsHidden;
			}
		}

		var extracting = Phase is MinibossAbilityPhase.Extracting or MinibossAbilityPhase.Lifting
			or MinibossAbilityPhase.Regenerating or MinibossAbilityPhase.Returning;
		if (extracting && visible)
		{
			if (!_beam.IsValid())
			{
				_beam = TractorBeamVisual.Create(
					scene: Scene,
					height: 220f,
					diameter: 180f
				);
			}

			_beam.Refresh(groundPosition: Origin, progress: 0.2f + Progress() * 0.6f);
		}
		else if (_beam.IsValid())
		{
			_beam.GameObject.Destroy();
		}

		_marker.Enabled = visible && (Phase is MinibossAbilityPhase.Teleporting or MinibossAbilityPhase.Burrowing
			or MinibossAbilityPhase.Emerging || extracting || (Kind == MinibossAttackKind.ArmoredBruiser && _enemy.Armor > 0));
		var center = Destination;
		var portion = 1f;
		if (extracting)
		{
			center = Origin;
			portion = (1f - ExtractionDamage / System.MathF.Max(1f, InterruptDamage)).Clamp(0f, 1f);
		}
		else if (Kind == MinibossAttackKind.ArmoredBruiser)
		{
			center = WorldPosition;
			portion = _enemy.Armor / (float)System.Math.Max(1, InitialArmor);
		}

		var radius = Kind == MinibossAttackKind.Burrower ? 70f : 35f;
		for (var i = 0; i < _marker.VectorPoints.Count; i++)
		{
			var angle = i / 64f * System.MathF.PI * 2f * portion;
			var offset = new Vector3(
				x: System.MathF.Cos(angle) * radius,
				y: System.MathF.Sin(angle) * radius,
				z: 4f
			);
			_marker.VectorPoints[i] = center + offset;
		}

		_trail.Enabled = visible && Phase is MinibossAbilityPhase.Windup or MinibossAbilityPhase.Charging or MinibossAbilityPhase.Burrowing;
		_trail.VectorPoints[0] = Origin + Vector3.Up * 4f;
		_trail.VectorPoints[1] = (Phase == MinibossAbilityPhase.Burrowing ? WorldPosition : Destination) + Vector3.Up * 4f;
		_trail.Width = Kind == MinibossAttackKind.Burrower ? 12f : 56f;
		_shield.Enabled = visible && Kind == MinibossAttackKind.ShieldBearer && Phase == MinibossAbilityPhase.Ready;
		var facing = _enemy.Controller.EyeAngles.ToRotation();
		for (var i = 0; i < _shield.VectorPoints.Count; i++)
		{
			var direction = Rotation.FromYaw(-60f + i / 32f * 120f) * facing.Forward;
			_shield.VectorPoints[i] = WorldPosition + direction.WithZ(0f) * 35f + Vector3.Up * 40f;
		}
	}

	protected override void OnDisabled()
	{
		Cancel(force: true);
		foreach (var entry in _renderers)
		{
			if (entry.Renderer.IsValid())
			{
				entry.Renderer.Enabled = entry.Enabled;
			}
		}

		if (_visual.IsValid())
		{
			_visual.Destroy();
		}

		if (_beam.IsValid())
		{
			_beam.GameObject.Destroy();
		}
	}
}

using Sandbox;

/// <summary>An enemy that shoots projectiles and wanders between shots instead of punching.</summary>
public sealed class GameEnemyRanged : GameEnemy
{
	public override GameEnemyKind Kind => GameEnemyKind.Ranged;
	[Property, Range(0, 100), Description("XP dropped by this ranged variant instead of the base enemy reward.")] public override int ExperienceDrop { get; set; } = 4;
	[Property, Range(1f, 2000f)] public float FiringRange { get; set; } = 400f;
	[Property, Range(0.1f, 10f)] public float ShotInterval { get; set; } = 2f;
	[Property, Range(0.1f, 5f), Description("Charge time before each shot, in seconds.")] public float ShotWindup { get; set; } = 0.5f;
	[Property, Range(1f, 1000f)] public float Damage { get; set; } = 10f;
	[Property, Range(1f, 2000f)] public float ProjectileSpeed { get; set; } = 300f;
	[Property, Range(0.1f, 16f)] public float ProjectileRadius { get; set; } = 6f;

	// Keeps enemies that arrive together from firing in volleys.
	private const float ShotIntervalVariation = 0.25f;

	[Sync(SyncFlags.FromHost)] private bool IsCharging { get; set; }
	private float _chargeEndTime;
	private float _nextShotTime;
	private Vector3 _wanderDirection;
	protected override void UpdateCombat(PlayerController target, float distanceSquared)
	{
		if (!target.IsValid())
		{
			CancelAttack();
			return;
		}

		var aim = target.WorldPosition - WorldPosition;
		var horizontal = new Vector3(
			x: aim.x,
			y: aim.y,
			z: 0f
		);
		if (horizontal.LengthSquared > 0.001f)
		{
			UpdatePursuitFacing(direction: horizontal);
		}

		var stoppingDistance = Controller.BodyRadius + target.BodyRadius;
		if (TryAttack(target: target, wishVelocity: out var combatVelocity))
		{
			StopPursuitNavigation();
			if (combatVelocity.LengthSquared <= 0.001f)
			{
				StopAttackMovement();
			}
			else
			{
				SetPursuitMovement(velocity: combatVelocity, maximumSpeed: RangedMoveSpeed);
			}
		}
		else if (horizontal.LengthSquared > stoppingDistance * stoppingDistance)
		{
			var pursuitVelocity = GetPursuitVelocity(
				target: target,
				maximumSpeed: RangedMoveSpeed
			);
			if (pursuitVelocity.LengthSquared > 0.001f)
			{
				SetPursuitMovement(
					velocity: pursuitVelocity,
					maximumSpeed: RangedMoveSpeed
				);
			}
			else
			{
				StopAttackMovement();
			}
		}
		else
		{
			StopAttackMovement();
		}
	}

	private bool TryAttack(PlayerController target, out Vector3 wishVelocity)
	{
		wishVelocity = Vector3.Zero;
		if (!Networking.IsHost || IsProxy)
		{
			Log.Error("Ranged enemy attacks must run on the host.");
			return false;
		}

		var origin = WorldPosition + Vector3.Up * GameWeaponProjectile.CollisionHeight;
		var offset = target.WorldPosition + Vector3.Up * GameWeaponProjectile.CollisionHeight - origin;
		if (offset.LengthSquared > FiringRange * FiringRange)
		{
			CancelShot();
			return false;
		}

		if (Time.Now < _nextShotTime)
		{
			wishVelocity = GetWanderVelocity(targetOffset: offset);
			return true;
		}

		if (!IsCharging)
		{
			IsCharging = true;
			_chargeEndTime = Time.Now + ShotWindup;
			return true;
		}

		if (Time.Now < _chargeEndTime)
		{
			return true;
		}

		IsCharging = false;
		var intervalVariation = Game.Random.Float(1f - ShotIntervalVariation, 1f + ShotIntervalVariation);
		_nextShotTime = Time.Now + ShotInterval * intervalVariation;
		var shotDirection = offset.LengthSquared > 0.001f
			? offset.Normal : Controller.EyeAngles.ToRotation().Forward;
		GameWeaponProjectile.SpawnEnemy(
			shooter: this,
			position: origin,
			direction: shotDirection,
			damage: Damage,
			speed: ProjectileSpeed,
			radius: ProjectileRadius,
			range: FiringRange
		);
		PlayAttackAnimation();
		_wanderDirection = ChooseWanderDirection(target: target);
		wishVelocity = GetWanderVelocity(targetOffset: offset);
		return true;
	}

	private Vector3 ChooseWanderDirection(PlayerController target)
	{
		var allyDegrees = Scene.GetAllComponents<GameEnemyRanged>()
			.Where(ally => ally != this && ally.Active && ally.Health > 0f)
			.Where(ally => ally.WorldPosition.Distance(target.WorldPosition) <= FiringRange)
			.Select(ally => DegreesAround(target: target, enemy: ally));
		var ownDegrees = DegreesAround(target: target, enemy: this);
		var orbitDirection = RangedEnemySpacing.ChooseOrbitDirection(
			ownDegrees: ownDegrees,
			allyDegrees: allyDegrees,
			random: () => Game.Random.Float(0f, 1f)
		);
		var angle = Game.Random.Float(65f, 115f) * orbitDirection;
		return Rotation.FromYaw(ownDegrees + angle).Forward;
	}

	private static float DegreesAround(PlayerController target, GameEnemy enemy)
	{
		var offset = enemy.WorldPosition - target.WorldPosition;
		return System.MathF.Atan2(offset.y, offset.x).RadianToDegree();
	}

	private Vector3 GetWanderVelocity(Vector3 targetOffset)
	{
		if (_wanderDirection.LengthSquared <= 0.001f)
		{
			return Vector3.Zero;
		}

		var horizontal = new Vector3(
			x: targetOffset.x,
			y: targetOffset.y,
			z: 0f
		);
		var direction = _wanderDirection;
		// Steer back into firing range, or away from a player who is too close.
		if (horizontal.Length > FiringRange * 0.8f)
		{
			direction = (direction + horizontal.Normal * 2f).Normal;
		}
		else if (horizontal.Length < FiringRange * 0.35f && horizontal.LengthSquared > 0.001f)
		{
			direction = (direction - horizontal.Normal * 2f).Normal;
		}

		var origin = WorldPosition + Vector3.Up * GameWeaponProjectile.CollisionHeight;
		var trace = Scene.Trace.Sphere(
			radius: Controller.BodyRadius,
			from: origin,
			to: origin + direction * 48f
		)
			.IgnoreGameObjectHierarchy(GameObject)
			.Run();
		if (trace.StartedSolid)
		{
			return Vector3.Zero;
		}

		if (trace.Hit)
		{
			direction -= trace.Normal * System.MathF.Min(0f, direction.Dot(trace.Normal));
			direction = direction.WithZ(0f);
		}

		return direction * RangedMoveSpeed;
	}

	private void CancelShot()
	{
		IsCharging = false;
		_wanderDirection = Vector3.Zero;
	}

	protected override void CancelAttack()
	{
		CancelShot();
		base.CancelAttack();
	}
}

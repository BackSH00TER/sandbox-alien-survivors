using Sandbox;

/// <summary>Right stick aiming for the owning player: follows the stick, then leans gently toward a nearby target.</summary>
internal sealed class GameStickAim
{
	// Closer targets swing around the player too fast to follow smoothly, and are hard to miss anyway.
	private const float MinimumTargetDistance = 40f;
	private const float CrateRadius = 20f;
	private const float AssistResponse = 16f;
	// Prefers close targets, and the current one, when several are about as well aimed at.
	private const float DistancePenaltyDegrees = 6f;
	private const float CurrentTargetBonusDegrees = 2f;

	private readonly GamePlayer _player;
	private float? _stickYaw;
	private float _assistYaw;
	private float _aimDistance;
	private GameEntity _target;

	public GameStickAim(GamePlayer player)
	{
		_player = player;
	}

	/// <summary>Forgets the stick's direction, so the next update starts from wherever the player is aiming.</summary>
	public void Reset()
	{
		_stickYaw = null;
		_target = null;
	}

	/// <summary>Gets the point to aim at. Letting go of the stick keeps the last direction.</summary>
	/// <param name="cameraYaw">Yaw that points up the screen, in degrees.</param>
	/// <param name="freeDistance">How far out to aim when there is no target.</param>
	public Vector3 Update(float cameraYaw, float freeDistance)
	{
		if (!_stickYaw.HasValue)
		{
			_stickYaw = _player.Controller.EyeAngles.yaw;
			_assistYaw = 0f;
			_aimDistance = freeDistance;
		}

		var stickYaw = PlayerAim.TurnTowardStick(
			yaw: _stickYaw.Value,
			stick: ControllerInput.RightStick,
			cameraYaw: cameraYaw,
			maxTurnSpeed: _player.ControllerAimSpeed,
			deltaTime: Time.Delta
		);
		_stickYaw = stickYaw;

		var assistYaw = 0f;
		var aimDistance = freeDistance;
		_target = _player.ControllerAimAssist > 0f ? FindTarget(stickYaw) : null;
		if (_target.IsValid())
		{
			var candidate = Measure(target: _target, stickYaw: stickYaw);
			var strength = PlayerAim.AssistStrength(candidate.Miss) * _player.ControllerAimAssist;
			assistYaw = candidate.Angle * strength;
			// The muzzle sits to one side, so shots only line up with the target when aimed at its distance.
			aimDistance = freeDistance + (candidate.Distance - freeDistance) * strength;
		}

		// Only the assist is eased here, so gaining, losing or changing targets never jerks the aim.
		var ease = PlayerAim.EaseFraction(response: AssistResponse, deltaTime: Time.Delta);
		_assistYaw += (assistYaw - _assistYaw) * ease;
		_aimDistance += (aimDistance - _aimDistance) * ease;
		var direction = Rotation.FromYaw(stickYaw + _assistYaw).Forward;
		return _player.WorldPosition + direction * _aimDistance + Vector3.Up * GameWeaponProjectile.CollisionHeight;
	}

	private GameEntity FindTarget(float stickYaw)
	{
		GameEntity best = null;
		var bestScore = float.MaxValue;
		var range = _player.EffectiveAttackRange;
		foreach (var entity in _player.Scene.GetAllComponents<GameEntity>())
		{
			if (entity is not (GameEnemy or GameSupplyCrate) || !entity.CanTakeDamage || entity.Health <= 0f)
			{
				continue;
			}

			var candidate = Measure(target: entity, stickYaw: stickYaw);
			// Crates never attract the aim, but aiming right at one must not be pulled away to an enemy.
			var maxMiss = entity is GameEnemy ? PlayerAim.MaxAssistMiss : 0f;
			if (candidate.Distance < MinimumTargetDistance || candidate.Distance > range || candidate.Miss > maxMiss)
			{
				continue;
			}

			var score = candidate.Miss + candidate.Distance / range * DistancePenaltyDegrees;
			if (entity == _target)
			{
				score -= CurrentTargetBonusDegrees;
			}

			if (score >= bestScore || !HasClearShot(entity))
			{
				continue;
			}

			best = entity;
			bestScore = score;
		}

		return best;
	}

	private (float Angle, float Miss, float Distance) Measure(GameEntity target, float stickYaw)
	{
		var offset = (target.WorldPosition - _player.WorldPosition).WithZ(0f);
		var distance = offset.Length;
		var targetYaw = System.MathF.Atan2(offset.y, offset.x) * 180f / System.MathF.PI;
		var angle = PlayerAim.AngleDifference(from: stickYaw, to: targetYaw);
		var radius = target is GameEnemy enemy && enemy.Controller.IsValid()
			? enemy.Controller.BodyRadius * enemy.WorldScale.x
			: CrateRadius;
		var miss = PlayerAim.AssistMiss(
			angle: angle,
			targetRadius: radius,
			distance: distance
		);
		return (angle, miss, distance);
	}

	// Other enemies may stand in the way, since shooting them is fine too.
	private bool HasClearShot(GameEntity target)
	{
		var start = _player.WorldPosition + Vector3.Up * GameWeaponProjectile.CollisionHeight;
		var end = target.WorldPosition.WithZ(start.z);
		var trace = _player.Scene.Trace.Ray(from: start, to: end)
			.WithoutTags(
				GameEntity.PlayerCollisionTag,
				GameEntity.EnemyCollisionTag,
				GameEntity.EnemyRagdollCollisionTag
			)
			.Run();
		if (!trace.Hit)
		{
			return true;
		}

		var hitEntity = trace.GameObject.IsValid() ? trace.GameObject.GetComponentInParent<GameEntity>() : null;
		return hitEntity == target;
	}
}

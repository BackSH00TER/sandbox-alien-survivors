using Sandbox;

/// <summary>The hits of one melee swing, detected by the owning client like the bullets of other weapons.</summary>
internal static class GameMeleeAttack
{
	// Thick enough to connect with slim targets without reaching around walls.
	private const float TraceRadius = 8f;
	// Covers the half-width of the largest target, whose side can be in reach before its center is.
	private const float MaximumTargetRadius = 200f;

	public static void Swing(
		GamePlayer player,
		GameWeaponDefinition weapon,
		Vector3 forward,
		float swingDegrees,
		int bonusBullets,
		float damageMultiplier
	)
	{
		if (player.IsProxy)
		{
			Log.Error("Melee swings must be resolved by the player's owner.");
			return;
		}

		// A swing rolls its upgrades once, as a single bullet does.
		var effect = DamageEffectCatalog.Roll(player.ModifierStacks, () => Game.Random.Float());
		var modifiers = GameShotModifiers.CaptureBullet(player.ModifierStacks, () => Game.Random.Float());
		var damage = weapon.Damage * damageMultiplier * modifiers.CriticalDamageMultiplier;
		var splashDamage = modifiers.Splash ? damage * modifiers.SplashDamageMultiplier : 0f;
		var targetLimit = weapon.SwingTargets + bonusBullets + modifiers.AdditionalTargets;
		var targets = FindTargets(
			player: player,
			forward: forward,
			range: weapon.Range,
			swingDegrees: swingDegrees
		);
		foreach (var target in targets.Take(targetLimit))
		{
			var offset = (target.WorldPosition - player.WorldPosition).WithZ(0f);
			var direction = offset.IsNearZeroLength ? forward : offset.Normal;
			player.ReportBulletHit(
				target: target,
				direction: direction,
				damage: damage,
				splashDamage: splashDamage,
				slowDuration: modifiers.SlowDuration,
				criticalDamageMultiplier: modifiers.CriticalDamageMultiplier,
				effectType: effect?.Type ?? GameDamageType.Physical
			);
		}
	}

	/// <summary>Every damageable target the swing reaches, nearest first.</summary>
	private static List<GameEntity> FindTargets(
		GamePlayer player,
		Vector3 forward,
		float range,
		float swingDegrees
	)
	{
		var searchRange = range + MaximumTargetRadius;
		var candidates = player.Scene.GetAllComponents<GameEntity>()
			.Where(entity => entity is GameEnemy or GameSupplyCrate or GameDropship)
			.Where(entity => entity.Active && entity.CanTakeDamage && entity.Health > 0f)
			.Select(entity => (Entity: entity, Offset: (entity.WorldPosition - player.WorldPosition).WithZ(0f)))
			.Where(candidate => candidate.Offset.LengthSquared <= searchRange * searchRange)
			.OrderBy(candidate => candidate.Offset.LengthSquared);
		var targets = new List<GameEntity>();
		foreach (var candidate in candidates)
		{
			var direction = MeleeArc.ClosestDirection(
				forward: forward,
				targetOffset: candidate.Offset,
				swingDegrees: swingDegrees
			);
			var reached = CanReach(
				player: player,
				target: candidate.Entity,
				direction: direction,
				range: range
			);
			if (reached)
			{
				targets.Add(candidate.Entity);
			}
		}

		return targets;
	}

	// Uses the bullets' height and enemy hitboxes. Other targets do not block a swing, but walls do.
	private static bool CanReach(
		GamePlayer player,
		GameEntity target,
		Vector3 direction,
		float range
	)
	{
		var origin = player.WorldPosition + Vector3.Up * GameWeaponProjectile.CollisionHeight;
		var end = origin + direction * (range - TraceRadius);
		var hits = player.Scene.Trace
			.Sphere(
				radius: TraceRadius,
				from: origin,
				to: end
			)
			.WithoutTags(GameEntity.PlayerCollisionTag, GameEntity.EnemyRagdollCollisionTag)
			.UseHitboxes()
			.RunAll();
		foreach (var hit in hits)
		{
			var entity = hit.GameObject.IsValid() ? hit.GameObject.GetComponentInParent<GameEntity>() : null;
			if (entity == target)
			{
				return true;
			}

			if (!entity.IsValid())
			{
				return false;
			}
		}

		return false;
	}
}

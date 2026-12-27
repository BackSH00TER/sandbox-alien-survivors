using Sandbox;

/// <summary>Host-side results of a player bullet hit that the shooter detected.</summary>
internal static class GameBulletHit
{
	public static void Apply(
		GamePlayer shooter,
		GameEntity target,
		Vector3 direction,
		float damage,
		float splashDamage,
		float slowDuration,
		DamageEffectSettings effect
	)
	{
		if (!Networking.IsHost)
		{
			Log.Error("Bullet hits must be applied on the host.");
			return;
		}

		var gameManager = shooter.Scene.GetAllComponents<GameManager>().FirstOrDefault();
		if (!IsRoundInProgress(gameManager) || !target.IsValid() || !target.Active || !target.CanTakeDamage
			|| target.Health <= 0f || target is not (GameEnemy or GameSupplyCrate or GameDropship))
		{
			return;
		}

		var enemy = target as GameEnemy;
		// Capture visibility and the hit hierarchy before a lethal hit creates a corpse.
		var splashTargets = enemy.IsValid() && splashDamage > 0f ? FindSplashTargets(enemy) : null;
		if (splashTargets != null)
		{
			shooter.ShowSplashImpact(target.WorldPosition);
		}

		if (enemy.IsValid())
		{
			enemy.SetAggroTarget(shooter);
		}

		target.TakeDamage(
			amount: damage,
			hitDirection: direction,
			type: GameDamageType.Physical,
			attacker: shooter
		);
		if (slowDuration > 0f && enemy.IsValid() && enemy.CanTakeDamage)
		{
			enemy.ApplySlow(slowDuration);
		}

		if (effect != null && enemy.IsValid() && enemy.CanTakeDamage)
		{
			enemy.ApplyDamageEffect(effect, shooter);
			if (effect.IsTimed)
			{
				// Enemies often die before the first tick, so a bullet deals one second of the effect on impact.
				enemy.TakeDamage(
					amount: effect.DamagePerSecond,
					type: effect.Type,
					attacker: shooter
				);
			}
		}

		if (splashTargets != null)
		{
			ApplySplash(
				shooter: shooter,
				targets: splashTargets,
				direction: direction,
				damage: splashDamage,
				gameManager: gameManager
			);
		}
	}

	private static bool IsRoundInProgress(GameManager gameManager)
	{
		return !gameManager.IsValid() || gameManager.State == GameState.InProgress;
	}

	private static List<GameEnemy> FindSplashTargets(GameEnemy initialTarget)
	{
		var targets = new List<GameEnemy>();
		foreach (var enemy in initialTarget.Scene.GetAllComponents<GameEnemy>())
		{
			if (enemy == initialTarget || !enemy.Active || !enemy.CanTakeDamage
				|| (enemy.WorldPosition - initialTarget.WorldPosition).LengthSquared > GameShotModifiers.SplashRadius * GameShotModifiers.SplashRadius)
			{
				continue;
			}

			var visible = GameEntity.HasEffectLineOfSight(
				scene: initialTarget.Scene,
				originPosition: initialTarget.WorldPosition,
				originObject: initialTarget.GameObject,
				enemy: enemy
			);
			if (visible)
			{
				targets.Add(enemy);
			}
		}

		return targets;
	}

	private static void ApplySplash(
		GamePlayer shooter,
		List<GameEnemy> targets,
		Vector3 direction,
		float damage,
		GameManager gameManager
	)
	{
		foreach (var enemy in targets)
		{
			if (!shooter.IsValid() || !IsRoundInProgress(gameManager))
			{
				return;
			}

			if (!enemy.IsValid() || !enemy.Active || !enemy.CanTakeDamage)
			{
				continue;
			}

			enemy.SetAggroTarget(shooter);
			enemy.TakeDamage(
				amount: damage,
				hitDirection: direction,
				type: GameDamageType.Explosive,
				attacker: shooter
			);
		}
	}
}

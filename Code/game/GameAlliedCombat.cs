using Sandbox;

/// <summary>Visible enemy selection shared by autonomous allied attacks.</summary>
public static class GameAlliedCombat
{
	public static GameEnemy FindTarget(
		GameEntity ally,
		float range,
		bool horizontalRange = false
	)
	{
		GameEnemy target = null;
		var closest = range * range;
		foreach (var enemy in ally.Scene.GetAllComponents<GameEnemy>())
		{
			if (!enemy.Active || !enemy.CanTakeDamage || enemy.Health <= 0f)
			{
				continue;
			}

			var offset = enemy.WorldPosition - ally.WorldPosition;
			if (horizontalRange)
			{
				offset = offset.WithZ(0f);
			}
			var distance = offset.LengthSquared;
			if (distance < closest && HasClearShot(ally, enemy))
			{
				closest = distance;
				target = enemy;
			}
		}

		return target;
	}

	public static bool HasClearShot(GameEntity ally, GameEnemy enemy)
	{
		var height = Vector3.Up * GameWeaponProjectile.CollisionHeight;
		var trace = ally.Scene.Trace.FromTo(ally.WorldPosition + height, enemy.WorldPosition + height)
			.WithoutTags(GameEntity.PlayerCollisionTag)
			.IgnoreGameObjectHierarchy(ally.GameObject)
			.Run();
		return !trace.StartedSolid && (!trace.Hit
			|| (trace.GameObject.IsValid() && trace.GameObject.GetComponentInParent<GameEnemy>() == enemy));
	}
}

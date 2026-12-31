using System;

internal static class GameTargetHealthbarRules
{
	public static bool ShowsEnemy(GameEnemyKind kind, bool isMiniboss)
	{
		return kind == GameEnemyKind.Boss || isMiniboss;
	}

	public static bool TryGetHealthFraction(
		float health,
		float maxHealth,
		out float fraction
	)
	{
		fraction = 0f;
		if (!float.IsFinite(health) || !float.IsFinite(maxHealth) || health <= 0f || maxHealth <= 0f)
		{
			return false;
		}

		fraction = Math.Clamp(health / maxHealth, 0f, 1f);
		return true;
	}

	public static bool IsOnScreen(
		Vector2 screenPosition,
		float forwardDistance
	)
	{
		return float.IsFinite(forwardDistance) && forwardDistance > 0f
			&& float.IsFinite(screenPosition.x) && float.IsFinite(screenPosition.y)
			&& screenPosition.x >= 0f && screenPosition.x <= 1f
			&& screenPosition.y >= 0f && screenPosition.y <= 1f;
	}
}

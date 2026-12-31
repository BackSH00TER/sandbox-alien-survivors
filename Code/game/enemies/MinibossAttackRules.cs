using System;

public enum MinibossAttackKind
{
	Groundburst,
	FanVolley
}

/// <summary>Fixed, bounded promotions and shared attack geometry; no extra random draws.</summary>
public static class MinibossAttackRules
{
	public const float WindupSeconds = 1.1f;
	public const float RecoverySeconds = 0.6f;
	public const float CooldownSeconds = 5f;
	public const float CastRange = 420f;
	public const float BurstRadius = 110f;
	public const float VolleyRange = 600f;
	public const float VolleySpeed = 240f;
	public const float VolleySpreadDegrees = 22f;

	public static int DueSpawn(float elapsedSeconds, int completedSpawns)
	{
		if (!float.IsFinite(elapsedSeconds) || elapsedSeconds < 0f || completedSpawns < 0 || completedSpawns > 2)
		{
			throw new ArgumentOutOfRangeException(nameof(elapsedSeconds), "Miniboss progress requires a finite round clock and zero to two completed promotions.");
		}

		if (completedSpawns < 1 && elapsedSeconds >= 120f && elapsedSeconds < 150f)
		{
			return 1;
		}

		if (completedSpawns < 2 && elapsedSeconds >= 240f && elapsedSeconds < 270f)
		{
			return 2;
		}

		return 0;
	}

	public static bool ContainsBurst(
		float horizontalDistanceSquared,
		float heightDifference,
		float collisionHeight
	)
	{
		return float.IsFinite(horizontalDistanceSquared) && horizontalDistanceSquared >= 0f
			&& float.IsFinite(heightDifference) && float.IsFinite(collisionHeight) && collisionHeight >= 0f
			&& horizontalDistanceSquared <= BurstRadius * BurstRadius
			&& MathF.Abs(heightDifference) <= collisionHeight;
	}

	public static float VolleyYaw(int index)
	{
		if (index < 0 || index >= 3)
		{
			throw new ArgumentOutOfRangeException(nameof(index));
		}

		return (index - 1) * VolleySpreadDegrees;
	}
}

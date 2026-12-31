using System;

internal static class RangedEnemySpacingTests
{
	public static void Spreading()
	{
		Check(Choose(0f, 30f) == -1, "An ally counterclockwise must push the enemy clockwise.");
		Check(Choose(0f, -30f) == 1, "An ally clockwise must push the enemy counterclockwise.");
		Check(Choose(170f, -170f) == -1, "Angles must wrap around the target.");
		Check(Choose(0f, 10f, -60f, -80f) == -1, "Closer allies must matter more than distant ones.");
	}

	public static void Balanced()
	{
		Check(Choose(0f) == 1, "A lone enemy must use the random direction.");
		Check(Choose(0f, 0f) == 1, "Enemies at the same angle must use the random direction.");
		Check(Choose(0f, 120f, 180f) == 1, "Allies on the far side must not affect the direction.");
		var clockwise = RangedEnemySpacing.ChooseOrbitDirection(
			ownDegrees: 0f,
			allyDegrees: Array.Empty<float>(),
			random: () => 0f
		);
		Check(clockwise == -1, "Both random directions must be possible.");
	}

	private static int Choose(float ownDegrees, params float[] allyDegrees)
	{
		return RangedEnemySpacing.ChooseOrbitDirection(
			ownDegrees: ownDegrees,
			allyDegrees: allyDegrees,
			random: () => 0.9f
		);
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

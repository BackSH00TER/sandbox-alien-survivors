using System;

internal static class MinibossAttackTests
{
	public static void Promotions()
	{
		Check(MinibossAttackRules.DueSpawn(119.99f, 0) == 0, "Opening normal spawns must stay ordinary.");
		Check(MinibossAttackRules.DueSpawn(120f, 0) == 1, "The first promotion starts at two minutes.");
		Check(MinibossAttackRules.DueSpawn(149.99f, 0) == 1, "A full enemy cap may delay a promotion within its window.");
		Check(MinibossAttackRules.DueSpawn(150f, 0) == 0, "Expired promotions must not pile up.");
		Check(MinibossAttackRules.DueSpawn(120f, 1) == 0, "A resumed host must not repeat the first promotion.");
		Check(MinibossAttackRules.DueSpawn(239.99f, 1) == 0, "The second promotion cannot arrive early.");
		Check(MinibossAttackRules.DueSpawn(240f, 1) == 2, "The second promotion starts at four minutes.");
		Check(MinibossAttackRules.DueSpawn(240f, 0) == 2, "Skipping the first window must not replay its attack type.");
		Check(MinibossAttackRules.DueSpawn(269.99f, 1) == 2, "The second window remains open before the boss reservation.");
		foreach (var elapsed in new[] { 270f, 300f, 330f, 600f })
		{
			Check(MinibossAttackRules.DueSpawn(elapsed, 0) == 0, "No catch-up miniboss may enter the reserved boss window or post-boss round.");
		}

		Check(MinibossAttackRules.DueSpawn(240f, 2) == 0, "A completed second promotion cannot repeat, even if its enemy died.");
		ExpectInvalid(() => MinibossAttackRules.DueSpawn(float.NaN, 0));
		ExpectInvalid(() => MinibossAttackRules.DueSpawn(120f, -1));
	}

	public static void BurstFootprint()
	{
		Check(Contains(0f, 0f), "A target at the marked center is hit.");
		Check(Contains(110f * 110f, 36f), "The visible outer boundary and collision height are inclusive.");
		Check(Contains(110f * 110f, -36f), "The vertical tolerance is symmetric.");
		Check(!Contains(110f * 110f + 1f, 0f), "Stepping outside the fixed warning ring avoids damage.");
		Check(!Contains(0f, 36.01f), "Players on another floor must not be hit.");
		Check(!Contains(float.NaN, 0f) && !Contains(0f, float.PositiveInfinity), "Invalid positions cannot hit.");
	}

	public static void VolleyLanes()
	{
		var left = MinibossAttackRules.VolleyYaw(0);
		var middle = MinibossAttackRules.VolleyYaw(1);
		var right = MinibossAttackRules.VolleyYaw(2);
		Check(left < middle && middle < right && middle == 0f && left == -right,
			"Three committed rays must be distinct and symmetric around the locked target direction.");
		var halfGapRadians = (right - middle) * 0.5f * MathF.PI / 180f;
		var clearanceAt160Units = MathF.Sin(halfGapRadians) * 160f;
		Check(clearanceAt160Units > 16f + 6f, "A standard player must fit between adjacent six-unit projectiles at 160 units.");
		ExpectInvalid(() => MinibossAttackRules.VolleyYaw(-1));
		ExpectInvalid(() => MinibossAttackRules.VolleyYaw(3));
	}

	private static bool Contains(float horizontalDistanceSquared, float heightDifference)
	{
		return MinibossAttackRules.ContainsBurst(
			horizontalDistanceSquared: horizontalDistanceSquared,
			heightDifference: heightDifference,
			collisionHeight: 36f
		);
	}

	private static void ExpectInvalid(Action action)
	{
		try
		{
			action();
		}
		catch (ArgumentOutOfRangeException)
		{
			return;
		}

		throw new Exception("Invalid miniboss state must be rejected explicitly.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new Exception(message);
		}
	}
}

using System;

internal static class EnemyFlailTests
{
	public static void ArmMotion()
	{
		foreach (var outward in new[] { Vector3.Left, -Vector3.Left, Vector3.Forward + Vector3.Up * 5f })
		{
			var lowest = 1f;
			var highest = -1f;
			for (var step = 0; step < 200; step++)
			{
				var time = step * 0.01f;
				var direction = EnemyFlailMotion.ArmDirection(
					outward: outward,
					time: time,
					phase: 0.4f,
					isLeft: true
				);
				Check(MathF.Abs(direction.Length - 1f) < 0.001f, "Arm directions must stay normalized.");
				Check(Vector3.Dot(direction, outward.WithZ(0f).Normal) > 0f, "Arms must never swing through the body.");
				lowest = MathF.Min(lowest, direction.z);
				highest = MathF.Max(highest, direction.z);
			}

			Check(lowest < 0f && highest > 0.7f, "A flail must swing from below the shoulder to overhead.");
		}
	}

	public static void LandingBlend()
	{
		Check(EnemyFlailMotion.Weight(0f) == 1f && EnemyFlailMotion.Weight(0.75f) == 1f,
			"Enemies must flail fully for most of the descent.");
		Check(EnemyFlailMotion.Weight(1f) == 0f, "Arms must return to the animated pose by touchdown.");
		var nearLanding = EnemyFlailMotion.Weight(0.9f);
		Check(nearLanding > 0f && nearLanding < 1f, "Arms must ease out instead of snapping at touchdown.");
	}

	public static void ArmsAreIndependent()
	{
		var largestDifference = 0f;
		for (var step = 0; step < 100; step++)
		{
			var time = step * 0.01f;
			var left = EnemyFlailMotion.ArmDirection(
				outward: Vector3.Left,
				time: time,
				phase: 0f,
				isLeft: true
			);
			var right = EnemyFlailMotion.ArmDirection(
				outward: -Vector3.Left,
				time: time,
				phase: 0f,
				isLeft: false
			);
			largestDifference = MathF.Max(largestDifference, MathF.Abs(left.z - right.z));
			var forearm = EnemyFlailMotion.ForearmDegrees(
				time: time,
				phase: 0f,
				isLeft: true
			);
			Check(MathF.Abs(forearm) <= EnemyFlailMotion.ForearmSwingDegrees, "Forearm swing must respect its limit.");
		}

		Check(largestDifference > 0.5f, "Opposite arms must flail out of phase.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

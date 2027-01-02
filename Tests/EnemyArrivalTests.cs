using System;

internal static class EnemyArrivalTests
{
	internal static void GroupAndSpacing()
	{
		var end = 0f;
		for (var count = 0; count < 4; count++)
		{
			var due = count * 0.33f;
			Check(EnemyArrivalSchedule.CanAccept(
				count: count,
				endTime: end,
				now: due
			), "Four due spawns must fit a single transport.");
			var start = EnemyArrivalSchedule.NextStart(
				count: count,
				endTime: end,
				now: due
			);
			Check(MathF.Abs(start - count * 2.25f) < 0.001f,
				"Existing two-second descents must never overlap and must have a quarter-second beam gap.");
			end = start + 2f;
		}

		Check(!EnemyArrivalSchedule.CanAccept(
			count: 4,
			endTime: end,
			now: 1.32f
		), "A fifth due spawn must use another UFO, not grow a queue.");
	}

	internal static void ExpiryAndReset()
	{
		Check(!EnemyArrivalSchedule.CanAccept(
			count: 1,
			endTime: 2f,
			now: 2.251f
		), "A departed UFO cannot receive a phantom passenger.");
		Check(EnemyArrivalSchedule.NextStart(
			count: 0,
			endTime: 0f,
			now: 30f
		) == 30f, "A new transport must start now, not replay an old queue.");
		var resumed = EnemyArrivalSchedule.NextStart(
			count: 2,
			endTime: 4.25f,
			now: 3f
		);
		Check(resumed == 4.5f, "A reconstructed replicated schedule must retain exactly one next arrival.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

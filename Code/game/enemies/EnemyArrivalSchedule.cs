using System;

/// <summary>Schedules already-consumed spawns, never requests additional enemies.</summary>
public static class EnemyArrivalSchedule
{
	public const int Capacity = 4;
	public const float BeamGap = 0.25f;
	public static bool CanAccept(
		int count,
		float endTime,
		float now
	)
	{
		Validate(count: count, endTime: endTime, now: now);
		return count < Capacity && (count == 0 || now <= endTime + BeamGap);
	}

	public static float NextStart(
		int count,
		float endTime,
		float now
	)
	{
		Validate(count: count, endTime: endTime, now: now);
		if (!CanAccept(count: count, endTime: endTime, now: now))
		{
			throw new InvalidOperationException("UFO cannot accept another arrival.");
		}

		return count == 0 ? now : MathF.Max(now, endTime + BeamGap);
	}

	private static void Validate(
		int count,
		float endTime,
		float now
	)
	{
		if (count < 0 || count > Capacity || !float.IsFinite(endTime) || !float.IsFinite(now))
		{
			throw new ArgumentException("Arrival requires a bounded passenger count and finite times.");
		}
	}
}

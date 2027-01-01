using System;

/// <summary>Cosmetic lighting sampled directly from the shared round clock, starting at authored noon.</summary>
public static class DayNightCycle
{
	public const float DefaultDurationSeconds = 600f;

	public static float PhaseAt(float elapsedSeconds, float durationSeconds)
	{
		if (!float.IsFinite(elapsedSeconds) || elapsedSeconds < 0f)
		{
			throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
		}
		if (!float.IsFinite(durationSeconds) || durationSeconds < 10f)
		{
			throw new ArgumentOutOfRangeException(nameof(durationSeconds));
		}

		return (elapsedSeconds % durationSeconds) / durationSeconds;
	}

	public static float NightAmountAt(float phase)
	{
		if (!float.IsFinite(phase) || phase < 0f || phase > 1f)
		{
			throw new ArgumentOutOfRangeException(nameof(phase));
		}

		var distanceFromNoon = Math.Min(phase, 1f - phase);
		var transitionProgress = (distanceFromNoon - 0.15f) / 0.2f;
		var transition = Math.Clamp(
			value: transitionProgress,
			min: 0f,
			max: 1f
		);
		return transition * transition * (3f - 2f * transition);
	}

	public static float TwilightAmountAt(float phase)
	{
		var night = NightAmountAt(phase);
		return 4f * night * (1f - night);
	}
}

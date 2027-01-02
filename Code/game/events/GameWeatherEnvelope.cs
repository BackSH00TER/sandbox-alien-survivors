using System;

/// <summary>Shared event-age presentation, including late joins, drying and snow melt.</summary>
public static class GameWeatherEnvelope
{
	public const float DurationSeconds = 90f;
	public const float FadeSeconds = 10f;

	public static float StrengthAt(float age)
	{
		ValidateAge(age);
		if (age <= 0f || age >= DurationSeconds)
		{
			return 0f;
		}

		var fadeAge = MathF.Min(age, DurationSeconds - age);
		var fade = MathF.Min(1f, fadeAge / FadeSeconds);
		var variation = 0.5f - 0.5f * MathF.Cos(age * MathF.PI / 20f);
		return fade * (0.2f + 0.8f * variation);
	}

	public static float WetnessAt(float age)
	{
		ValidateAge(age);
		if (age <= 0f || age >= DurationSeconds)
		{
			return 0f;
		}

		return MathF.Min(1f, age / 40f) * MathF.Min(1f, (DurationSeconds - age) / 15f);
	}

	public static float SnowCoverageAt(float age)
	{
		ValidateAge(age);
		if (age <= 0f || age >= DurationSeconds)
		{
			return 0f;
		}

		return MathF.Min(1f, age / 60f) * MathF.Min(1f, (DurationSeconds - age) / 20f);
	}

	private static void ValidateAge(float age)
	{
		if (!float.IsFinite(age))
		{
			throw new ArgumentOutOfRangeException(nameof(age), "Weather age must be finite.");
		}
	}
}

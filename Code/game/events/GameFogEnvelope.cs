/// <summary>Shared weather timing, evaluated against the replicated event age on every peer.</summary>
public static class GameFogEnvelope
{
	public const float DurationSeconds = 60f;
	public const float FadeSeconds = 20f;

	public static float StrengthAt(float elapsedSeconds)
	{
		if (!float.IsFinite(elapsedSeconds))
		{
			throw new System.ArgumentOutOfRangeException(nameof(elapsedSeconds), "Fog age must be finite.");
		}

		var fadeIn = elapsedSeconds / FadeSeconds;
		var fadeOut = (DurationSeconds - elapsedSeconds) / FadeSeconds;
		var amount = System.MathF.Min(fadeIn, fadeOut);
		return System.Math.Clamp(
			value: amount,
			min: 0f,
			max: 1f
		);
	}
}

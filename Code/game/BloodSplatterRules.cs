/// <summary>Engine-independent limits that keep blood effects cheap in large fights.</summary>
public static class BloodSplatterRules
{
	public const int MaxDecals = 120;
	public const int MaxBursts = 24;
	public const float KillDecalLifetime = 9f;
	public const float HitDecalLifetime = 4f;

	/// <summary>Hits leave fewer ground splats as the scene fills up, reserving room for deaths.</summary>
	public static float HitDecalChance(int activeDecals)
	{
		var usage = System.Math.Clamp(
			value: activeDecals / (MaxDecals * 0.75f),
			min: 0f,
			max: 1f
		);
		return 0.6f * (1f - usage);
	}

	public static int ParticleCount(bool isKill, int activeBursts)
	{
		if (activeBursts >= MaxBursts)
		{
			return 0;
		}

		var count = isKill ? 26 : 9;
		return activeBursts >= MaxBursts / 2 ? count / 2 : count;
	}

	/// <summary>Quickly spreads to full size, like liquid landing on the ground.</summary>
	public static float DecalScale(float age)
	{
		var progress = System.Math.Clamp(
			value: age / 0.18f,
			min: 0f,
			max: 1f
		);
		var remaining = 1f - progress;
		return 1f - remaining * remaining * remaining;
	}

	/// <summary>Stays solid for the first half of its life, then fades out.</summary>
	public static float DecalAlpha(float age, float lifetime)
	{
		var fade = System.Math.Clamp(
			value: age / lifetime * 2f - 1f,
			min: 0f,
			max: 1f
		);
		return 1f - fade * fade;
	}
}

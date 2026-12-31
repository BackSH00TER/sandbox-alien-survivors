using System;
using System.Linq;

internal static class BloodSplatterTests
{
	public static void Limits()
	{
		var emptyChance = BloodSplatterRules.HitDecalChance(0);
		var busyChance = BloodSplatterRules.HitDecalChance(BloodSplatterRules.MaxDecals / 2);
		Check(emptyChance > busyChance && busyChance > 0f, "Hits must leave fewer splats as the scene fills up.");
		Check(BloodSplatterRules.HitDecalChance(BloodSplatterRules.MaxDecals) == 0f,
			"Hits must not replace death splats when the scene is full.");
		var kill = BloodSplatterRules.ParticleCount(isKill: true, activeBursts: 0);
		var hit = BloodSplatterRules.ParticleCount(isKill: false, activeBursts: 0);
		var busyKill = BloodSplatterRules.ParticleCount(isKill: true, activeBursts: BloodSplatterRules.MaxBursts / 2);
		var fullKill = BloodSplatterRules.ParticleCount(isKill: true, activeBursts: BloodSplatterRules.MaxBursts);
		Check(kill > hit && hit > 0, "Deaths must spray more blood than hits.");
		Check(busyKill < kill && busyKill > 0 && fullKill == 0, "Sprays must shrink and then stop at the burst limit.");
	}

	public static void DecalLifetime()
	{
		const float lifetime = BloodSplatterRules.KillDecalLifetime;
		Check(BloodSplatterRules.DecalScale(0f) == 0f && BloodSplatterRules.DecalScale(1f) == 1f,
			"Splats must spread from nothing to full size.");
		Check(BloodSplatterRules.DecalAlpha(age: lifetime * 0.5f, lifetime: lifetime) == 1f,
			"Splats must stay solid for the first half of their life.");
		Check(BloodSplatterRules.DecalAlpha(age: lifetime, lifetime: lifetime) == 0f,
			"Splats must be invisible before they are removed.");
	}

	public static void Shapes()
	{
		const int size = 128;
		var first = BloodSplatShape.Splat(size: size, seed: 1);
		var repeated = BloodSplatShape.Splat(size: size, seed: 1);
		var second = BloodSplatShape.Splat(size: size, seed: 2);
		Check(first.Length == size * size * 4, "Splats must fill an RGBA texture.");
		Check(first.SequenceEqual(repeated) && !first.SequenceEqual(second), "Seeds must give stable, distinct splats.");
		for (var seed = 1; seed <= 4; seed++)
		{
			var pixels = BloodSplatShape.Splat(size: size, seed: seed);
			Check(Alpha(pixels: pixels, size: size, x: size / 2, y: size / 2) == 255, "Splats need a solid center.");
			for (var edge = 0; edge < size; edge++)
			{
				Check(Alpha(pixels: pixels, size: size, x: edge, y: 0) == 0
					&& Alpha(pixels: pixels, size: size, x: edge, y: size - 1) == 0
					&& Alpha(pixels: pixels, size: size, x: 0, y: edge) == 0
					&& Alpha(pixels: pixels, size: size, x: size - 1, y: edge) == 0,
					"Splats must not be cut off at the texture edge.");
			}
		}
	}

	private static byte Alpha(
		byte[] pixels,
		int size,
		int x,
		int y
	)
	{
		return pixels[(y * size + x) * 4 + 3];
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

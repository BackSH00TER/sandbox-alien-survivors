using System;

internal static class RainMotionTests
{
	internal static void Movement()
	{
		var offset = new Vector3(
			x: 899f,
			y: 899f,
			z: 90f
		);
		var moving = new GameRainMotion(offset: offset);
		var stationary = new GameRainMotion(offset: offset);
		var landmark = Vector3.One * 100f;
		var previous = Vector3.Zero;
		for (var step = 0; step < 13; step++)
		{
			var age = step / 120f;
			var center = landmark + Vector3.Forward * step * 100f;
			var expected = stationary.PositionAt(age: age, emissionCenter: landmark);
			var actual = moving.PositionAt(age: age, emissionCenter: center);
			Check((actual - expected).Length < 0.001f,
				"Living rain must fall identically relative to world landmarks while the emitter moves.");
			var frozen = moving.PositionAt(age: age, emissionCenter: center + Vector3.One * 10000f);
			Check((frozen - actual).Length < 0.001f, "Camera teleports must not translate living rain.");
			if (step > 0)
			{
				Check((expected - previous).Length < 7f,
					"Rain drift must not wrap sideways during a drop's lifetime.");
				Check(MathF.Abs(expected.z - previous.z + 6f) < 0.001f,
					"Rain must retain its 720 world-unit-per-second fall speed.");
			}
			previous = expected;
		}
	}

	internal static void Respawn()
	{
		var motion = new GameRainMotion(offset: Vector3.Zero);
		var initial = motion.PositionAt(age: 0f, emissionCenter: Vector3.Zero);
		Check(motion.Opacity == 0f, "Rain must be invisible at birth to avoid recycle popping.");
		var endAge = 240f / 720f;
		motion.PositionAt(age: endAge - 0.0001f, emissionCenter: Vector3.One * 5000f);
		Check(motion.Opacity < 0.01f, "Rain must fade before its position is recycled.");
		var reborn = motion.PositionAt(age: endAge, emissionCenter: Vector3.One * 5000f);
		Check(motion.Opacity < 0.001f && reborn.z > initial.z + 4999f,
			"Only a newly born drop may use the camera's new world position and ground height.");
		motion.PositionAt(age: endAge + 0.1f, emissionCenter: Vector3.Zero);
		Check(motion.Opacity == 1f, "Reborn drops must return to full cosmetic opacity.");
		foreach (var invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
		{
			try
			{
				motion.PositionAt(age: invalid, emissionCenter: Vector3.Zero);
			}
			catch (ArgumentOutOfRangeException)
			{
				continue;
			}
			throw new InvalidOperationException("Nonfinite rain ages must be rejected.");
		}
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

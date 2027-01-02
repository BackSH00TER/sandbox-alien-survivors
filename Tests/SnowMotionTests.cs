using System;

internal static class SnowMotionTests
{
	internal static void Movement()
	{
		var offset = new Vector3(
			x: 1399f,
			y: 1399f,
			z: 100f
		);
		var moving = new GameSnowMotion(offset: offset, index: 0);
		var stationary = new GameSnowMotion(offset: offset, index: 0);
		var landmark = Vector3.One * 100f;
		for (var step = 0; step < 120; step++)
		{
			var age = step / 60f;
			var center = landmark + Vector3.Forward * step * 10f;
			var expected = stationary.PositionAt(age: age, emissionCenter: landmark);
			var actual = moving.PositionAt(age: age, emissionCenter: center);
			Check((actual - expected).Length < 0.001f,
				"Existing flakes must fall identically relative to world landmarks while the emitter moves.");
			var frozen = moving.PositionAt(age: age, emissionCenter: center + Vector3.One * 10000f);
			Check((frozen - actual).Length < 0.001f,
				"Even a camera teleport must not translate an existing flake.");
			if (step > 0)
			{
				var previous = stationary.PositionAt(age: age - 1f / 60f, emissionCenter: landmark);
				Check((expected - previous).Length < 2f,
					"Horizontal drift must not wrap and pop midway through a flake's lifetime.");
			}
		}
	}

	internal static void Respawn()
	{
		var motion = new GameSnowMotion(offset: Vector3.Zero, index: 0);
		var initial = motion.PositionAt(age: 0f, emissionCenter: Vector3.Zero);
		Check(motion.Opacity == 0f, "Birth must be invisible so recycling cannot pop or stretch.");
		var endAge = 500f / 65f;
		motion.PositionAt(age: endAge - 0.001f, emissionCenter: Vector3.One * 5000f);
		Check(motion.Opacity < 0.01f, "The old flake must fade out before its position is recycled.");
		var reborn = motion.PositionAt(age: endAge, emissionCenter: Vector3.One * 5000f);
		Check(motion.Opacity < 0.001f && reborn.z > initial.z + 4999f,
			"Only a new birth may adopt the moving emitter, including its new ground height.");
		motion.PositionAt(age: endAge + 1f, emissionCenter: Vector3.Zero);
		Check(motion.Opacity == 1f, "Reborn snow must regain full cosmetic opacity.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

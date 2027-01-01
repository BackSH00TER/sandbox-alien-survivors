using System;

internal static class CrateDeliveryMotion
{
	public static float HeightAt(
		float height,
		float speed,
		float age
	)
	{
		if (!float.IsFinite(height) || height < 0f
			|| !float.IsFinite(speed) || speed <= 0f || !float.IsFinite(age))
		{
			throw new ArgumentOutOfRangeException(nameof(height), "Delivery requires finite height, positive speed and finite age.");
		}

		return MathF.Max(0f, height - speed * MathF.Max(0f, age));
	}
}

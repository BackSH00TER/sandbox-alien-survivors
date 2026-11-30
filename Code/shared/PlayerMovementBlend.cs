using System;
using Sandbox;

internal static class PlayerMovementBlend
{
	private const float Smoothing = 12f;

	public static Vector2 Target(Vector3 localVelocity)
	{
		if (localVelocity.WithZ(0f).LengthSquared <= 25f)
		{
			return Vector2.Zero;
		}

		var largestAxis = MathF.Max(MathF.Abs(localVelocity.x), MathF.Abs(localVelocity.y));
		return new Vector2(localVelocity.x / largestAxis, localVelocity.y / largestAxis);
	}

	public static Vector2 Smooth(
		Vector2 current,
		Vector2 target,
		float delta
	)
	{
		var weight = 1f - MathF.Exp(-Smoothing * delta);
		return current + (target - current) * weight;
	}
}

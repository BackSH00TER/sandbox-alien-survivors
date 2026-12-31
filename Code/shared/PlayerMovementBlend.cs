using System;
using Sandbox;

internal static class PlayerMovementBlend
{
	private const float Smoothing = 12f;

	// Slow enough that the feet finish a step after a quick flick of the aim.
	private const float TurnSpeedSmoothing = 8f;
	private const float MinShuffleTurnSpeed = 30f;
	private const float FullShuffleTurnSpeed = 180f;
	// Partial strafe weight, so the steps stay a little shorter than full strides.
	private const float MaxShuffle = 0.8f;

	public static Vector2 Target(Vector3 localVelocity)
	{
		if (localVelocity.WithZ(0f).LengthSquared <= 25f)
		{
			return Vector2.Zero;
		}

		var largestAxis = MathF.Max(MathF.Abs(localVelocity.x), MathF.Abs(localVelocity.y));
		return new Vector2(localVelocity.x / largestAxis, localVelocity.y / largestAxis);
	}

	/// <summary>Smoothed body turn speed in degrees per second, positive to the left.</summary>
	public static float SmoothTurnSpeed(
		float current,
		float yawChange,
		float delta
	)
	{
		return current * MathF.Exp(-TurnSpeedSmoothing * delta) + yawChange * TurnSpeedSmoothing;
	}

	/// <summary>Short side steps that shuffle the feet while a standing player turns.</summary>
	public static Vector2 TurnInPlaceTarget(float turnSpeed)
	{
		var range = FullShuffleTurnSpeed - MinShuffleTurnSpeed;
		var amount = Math.Clamp((MathF.Abs(turnSpeed) - MinShuffleTurnSpeed) / range, 0f, 1f);
		return new Vector2(0f, MathF.Sign(turnSpeed) * amount * MaxShuffle);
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

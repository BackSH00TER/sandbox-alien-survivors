using System;

/// <summary>Reach rules for melee swings, shared by gameplay and deterministic tests.</summary>
public static class MeleeArc
{
	/// <summary>Extra swing angle for each bonus bullet, so Bonus Volley also helps melee weapons.</summary>
	public const float DegreesPerBonusBullet = 30f;

	public static float SwingDegrees(float baseDegrees, int bonusBullets)
	{
		return MathF.Min(360f, baseDegrees + DegreesPerBonusBullet * bonusBullets);
	}

	/// <summary>
	/// Flat direction within the swing that points closest to the target. Testing along it also catches
	/// a wide target whose center is outside the swing but whose side is inside.
	/// </summary>
	public static Vector3 ClosestDirection(
		Vector3 forward,
		Vector3 targetOffset,
		float swingDegrees
	)
	{
		var flatOffset = targetOffset.WithZ(0f);
		if (flatOffset.LengthSquared < 0.01f)
		{
			return forward;
		}

		var forwardYaw = MathF.Atan2(forward.y, forward.x);
		var targetYaw = MathF.Atan2(flatOffset.y, flatOffset.x);
		var difference = MathF.IEEERemainder(targetYaw - forwardYaw, MathF.Tau);
		var halfSwing = swingDegrees * MathF.PI / 360f;
		var yaw = forwardYaw + Math.Clamp(difference, -halfSwing, halfSwing);
		return new Vector3(
			x: MathF.Cos(yaw),
			y: MathF.Sin(yaw),
			z: 0f
		);
	}
}

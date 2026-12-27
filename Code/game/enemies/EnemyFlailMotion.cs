/// <summary>Engine-independent arm motion for enemies flailing in the UFO beam.</summary>
public static class EnemyFlailMotion
{
	public const float SwingSpeed = 13f;
	public const float ForearmSwingDegrees = 50f;

	/// <summary>
	/// Windmilling direction for one arm. Outward points from the body to the shoulder, and opposite arms
	/// swing out of phase so the enemy never looks like it is waving with both hands.
	/// </summary>
	public static Vector3 ArmDirection(
		Vector3 outward,
		float time,
		float phase,
		bool isLeft
	)
	{
		var flatOutward = outward.WithZ(0f).Normal;
		var forward = Vector3.Cross(flatOutward, Vector3.Up);
		var angle = SwingAngle(
			time: time,
			phase: phase,
			isLeft: isLeft
		);
		var lift = 0.55f + 0.75f * System.MathF.Sin(angle);
		var reach = 0.7f * System.MathF.Cos(angle);
		return (flatOutward * 0.8f + Vector3.Up * lift + forward * reach).Normal;
	}

	public static float ForearmDegrees(float time, float phase, bool isLeft)
	{
		var angle = SwingAngle(
			time: time,
			phase: phase,
			isLeft: isLeft
		);
		return ForearmSwingDegrees * System.MathF.Sin(angle * 1.7f);
	}

	private static float SwingAngle(float time, float phase, bool isLeft)
	{
		// Slightly different speeds keep the arms from settling into a repeating pattern.
		return isLeft
			? time * SwingSpeed + phase
			: time * SwingSpeed * 0.87f + phase + System.MathF.PI;
	}
}

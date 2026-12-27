using System;
using Sandbox;

internal static class PlayerModelOrientation
{
	private static readonly Rotation ModelForwardOffset = Rotation.FromYaw(180f);
	// AnimGraph2 clips have a different root orientation from ModelDoc sequences.
	private static readonly Rotation GraphForwardOffset = Rotation.FromYaw(90f);

	/// <summary>World rotation that points the barrel along the aim, so running lean does not tip the held weapon.</summary>
	public static Rotation HeldWeaponAimCorrection(Rotation weaponRotation, Rotation aimFacing)
	{
		var weaponFacing = Rotation.LookAt(weaponRotation.Forward, Vector3.Up);
		return aimFacing * weaponFacing.Inverse;
	}

	public static Rotation ToModelRotation(Rotation facing)
	{
		return facing * ModelForwardOffset;
	}

	public static Rotation ToFacingRotation(Rotation modelRotation)
	{
		return modelRotation * ModelForwardOffset.Inverse;
	}

	public static Rotation ToGraphModelRotation(Rotation facing)
	{
		return facing * GraphForwardOffset;
	}

	public static Rotation ToGraphFacingRotation(Rotation modelRotation)
	{
		return modelRotation * GraphForwardOffset.Inverse;
	}

	public static Rotation UpdateGraphBodyRotation(
		Rotation modelRotation,
		Rotation aimFacing,
		float delta
	)
	{
		const float maxTorsoYaw = 45f;
		const float turnSmoothing = 12f;
		var bodyFacing = ToGraphFacingRotation(modelRotation);
		var torsoYaw = (aimFacing * bodyFacing.Inverse).Angles().yaw;
		var limitedYaw = Math.Clamp(torsoYaw, -maxTorsoYaw, maxTorsoYaw);
		var limitedFacing = Rotation.FromYaw(aimFacing.Angles().yaw - limitedYaw);
		var blend = 1f - MathF.Exp(-turnSmoothing * delta);
		var facing = Rotation.Slerp(limitedFacing, aimFacing, blend);
		return ToGraphModelRotation(facing);
	}
}

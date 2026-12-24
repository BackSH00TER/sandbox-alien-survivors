using System;
using Sandbox;

internal static class PlayerModelOrientation
{
	private static readonly Rotation ModelForwardOffset = Rotation.FromYaw(180f);
	// AnimGraph2 clips have a different root orientation from ModelDoc sequences.
	private static readonly Rotation GraphForwardOffset = Rotation.FromYaw(90f);
	// The imported hold_R attachment points sideways relative to the weapon.
	private static readonly Rotation HandForwardOffset = Rotation.FromYaw(90f);

	public static Rotation ToHeldWeaponRotation(Rotation handRotation)
	{
		return HandForwardOffset * handRotation;
	}

	public static Rotation HeldWeaponAimCorrection(Rotation handRotation, Rotation aimFacing)
	{
		var weaponRotation = ToHeldWeaponRotation(handRotation);
		var weaponFacing = Rotation.FromYaw(weaponRotation.Angles().yaw);
		var correctionYaw = (aimFacing * weaponFacing.Inverse).Angles().yaw;
		return Rotation.FromYaw(correctionYaw);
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

using Sandbox;

internal static class PlayerModelOrientation
{
	private static readonly Rotation ModelForwardOffset = Rotation.FromYaw(180f);
	// AnimGraph2 clips have a different root orientation from ModelDoc sequences.
	private static readonly Rotation GraphForwardOffset = Rotation.FromYaw(90f);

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
}

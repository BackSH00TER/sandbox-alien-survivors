using System;

/// <summary>Stable world-space slots: moving the leader moves the formation without cursor-driven orbiting.</summary>
public static class SurvivorFormation
{
	public static Vector3 Offset(int slot)
	{
		if (slot < 0)
		{
			throw new ArgumentOutOfRangeException(nameof(slot));
		}

		var ring = slot / 6;
		var radius = 96f + ring * 64f;
		var angle = slot % 6 * (MathF.PI / 3f);
		return new Vector3(
			x: MathF.Cos(angle) * radius,
			y: MathF.Sin(angle) * radius,
			z: 0f
		);
	}
}

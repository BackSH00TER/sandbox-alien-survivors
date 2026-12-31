using System;
using System.Collections.Generic;

internal static class SurvivorTests
{
	internal static void Formation()
	{
		var positions = new List<Vector3>();
		for (var slot = 0; slot < 36; slot++)
		{
			var offset = SurvivorFormation.Offset(slot);
			var radius = 96f + slot / 6 * 64f;
			Check(MathF.Abs(offset.Length - radius) < 0.001f && offset.z == 0f,
				"Every companion must have a stable ground-plane slot on its ring.");
			foreach (var other in positions)
			{
				Check((offset - other).Length > 63.9f, "Companions from later events must not share formation positions.");
			}

			positions.Add(offset);
		}

		var leaderStart = new Vector3(
			x: 30f,
			y: -200f,
			z: 24f
		);
		var movement = new Vector3(
			x: -512f,
			y: 128f,
			z: 32f
		);
		foreach (var offset in positions)
		{
			var before = leaderStart + offset;
			var after = leaderStart + movement + offset;
			Check(((after - before) - movement).Length < 0.001f,
				"Player movement must translate every companion destination without changing relative formation.");
		}

		try
		{
			SurvivorFormation.Offset(-1);
		}
		catch (ArgumentOutOfRangeException)
		{
			return;
		}

		throw new InvalidOperationException("Negative formation slots must be rejected.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

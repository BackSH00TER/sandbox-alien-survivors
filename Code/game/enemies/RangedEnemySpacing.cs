using System;
using System.Collections.Generic;

/// <summary>Spreads ranged enemies around their target instead of letting them shoot from one clump.</summary>
public static class RangedEnemySpacing
{
	/// <summary>Allies farther around the target than this do not affect which way an enemy strafes.</summary>
	public const float CrowdingDegrees = 90f;

	/// <summary>
	/// Returns 1 to circle counterclockwise around the target or -1 to circle clockwise, whichever leads away from
	/// the most crowded side. Angles are the directions from the target to each enemy. Picks randomly when balanced.
	/// </summary>
	public static int ChooseOrbitDirection(
		float ownDegrees,
		IEnumerable<float> allyDegrees,
		Func<float> random
	)
	{
		var crowding = 0f;
		foreach (var degrees in allyDegrees)
		{
			var difference = MathF.IEEERemainder(degrees - ownDegrees, 360f);
			var distance = MathF.Abs(difference);
			if (distance < CrowdingDegrees)
			{
				crowding += MathF.Sign(difference) * (1f - distance / CrowdingDegrees);
			}
		}

		if (MathF.Abs(crowding) > 0.001f)
		{
			return crowding > 0f ? -1 : 1;
		}

		return random() < 0.5f ? -1 : 1;
	}
}

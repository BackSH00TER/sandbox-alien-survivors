using System;

/// <summary>Shared placement limits used by the local preview and authoritative host validation.</summary>
public static class SentryRules
{
	public const float MinimumDistance = 64f;
	public const float MaximumDistance = 240f;
	public const float MaximumHeightDifference = 48f;
	public const float MinimumGroundNormal = 0.9f;
	public const float FootprintRadius = 20f;
	public const float MaximumSupportDifference = 6f;

	public static bool TryGetRemainingLife(
		float age,
		float lifetimeSeconds,
		out float remainingSeconds,
		out float fraction
	)
	{
		remainingSeconds = 0f;
		fraction = 0f;
		if (!float.IsFinite(age) || !float.IsFinite(lifetimeSeconds) || lifetimeSeconds <= 0f)
		{
			return false;
		}

		remainingSeconds = Math.Clamp(lifetimeSeconds - Math.Max(age, 0f), 0f, lifetimeSeconds);
		fraction = remainingSeconds / lifetimeSeconds;
		return remainingSeconds > 0f;
	}

	public static bool IsWithinReach(Vector3 playerPosition, Vector3 groundPosition)
	{
		var offset = groundPosition - playerPosition;
		var distanceSquared = offset.WithZ(0f).LengthSquared;
		return float.IsFinite(offset.x) && float.IsFinite(offset.y) && float.IsFinite(offset.z)
			&& distanceSquared >= MinimumDistance * MinimumDistance
			&& distanceSquared <= MaximumDistance * MaximumDistance
			&& MathF.Abs(offset.z) <= MaximumHeightDifference;
	}

	public static bool IsSupported(
		bool hit,
		bool startedSolid,
		Vector3 normal,
		float heightDifference
	)
	{
		return hit && !startedSolid && float.IsFinite(normal.z) && normal.z >= MinimumGroundNormal
			&& float.IsFinite(heightDifference) && MathF.Abs(heightDifference) <= MaximumSupportDifference;
	}
}

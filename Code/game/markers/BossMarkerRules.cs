using System;
using System.Collections.Generic;
using Sandbox;

internal readonly record struct BossMarkerTarget(
	Guid Id,
	Vector3 Position,
	bool Active,
	float Health
);

internal static class BossMarkerRules
{
	public static BossMarkerTarget? SelectTarget(
		IEnumerable<BossMarkerTarget> candidates,
		Guid? currentBossId,
		Guid playerId,
		Vector3 origin,
		bool roundInProgress
	)
	{
		if (!roundInProgress)
		{
			return null;
		}

		BossMarkerTarget? selected = null;
		float nearestDistance = float.PositiveInfinity;
		foreach (var candidate in candidates)
		{
			if (!candidate.Active || !float.IsFinite(candidate.Health) || candidate.Health <= 0f
				|| candidate.Id == playerId)
			{
				continue;
			}

			var offset = (candidate.Position - origin).WithZ(0f);
			float distance = offset.LengthSquared;
			if (!float.IsFinite(distance) || !float.IsFinite(candidate.Position.z))
			{
				continue;
			}

			if (candidate.Id == currentBossId)
			{
				return candidate;
			}

			if (!selected.HasValue || distance < nearestDistance
				|| (distance == nearestDistance && candidate.Id.CompareTo(selected.Value.Id) < 0))
			{
				selected = candidate;
				nearestDistance = distance;
			}
		}

		return selected;
	}
}

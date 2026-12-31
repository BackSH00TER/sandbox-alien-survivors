using System;

public enum MinibossAttackKind
{
	SplitArc = 0,
	FanVolley = 1,
	ArmoredBruiser = 2,
	TeleportHunter = 3,
	Extraction = 4,
	Burrower = 5,
	ShieldBearer = 6
}

/// <summary>Fixed, bounded promotions and shared attack geometry; no extra random draws.</summary>
public static class MinibossAttackRules
{
	public const float WindupSeconds = 1.1f;
	public const float RecoverySeconds = 0.6f;
	public const float CooldownSeconds = 5f;
	public const float CastRange = 420f;
	public const float ArcStartRadius = 80f;
	public const float ArcRange = 600f;
	public const float ArcSpeed = 240f;
	public const float ArcWidth = 12f;
	public const float ArcGapHalfDegrees = 18f;
	public const float ArcOuterDegrees = 75f;
	public const float ArcAimOffsetDegrees = 30f;
	public const float VolleyRange = 600f;
	public const float VolleySpeed = 240f;
	public const float VolleySpreadDegrees = 22f;
	public const int RosterSize = 7;
	public const float ExtractionTriggerFraction = 0.4f;
	public const float ExtractionHealFraction = 0.25f;

	public static MinibossAttackKind PromotionKind(Guid roundId, int opportunity)
	{
		if (opportunity < 1 || opportunity > 2)
		{
			throw new ArgumentOutOfRangeException(nameof(opportunity));
		}

		var bytes = roundId.ToByteArray();
		var seed = (uint)(bytes[0] | bytes[1] << 8 | bytes[2] << 16 | bytes[3] << 24);
		var first = (int)(seed % RosterSize);
		var step = 1 + (int)((seed / RosterSize) % (RosterSize - 1));
		return (MinibossAttackKind)(opportunity == 1 ? first : (first + step) % RosterSize);
	}

	public static bool ShouldTeleport(float healthFraction, int escapes)
	{
		return float.IsFinite(healthFraction) && healthFraction > 0f
			&& escapes >= 0 && escapes < 2 && healthFraction <= (escapes == 0 ? 0.7f : 0.35f);
	}

	public static float ExtractionInterruptDamage(int livingPlayers)
	{
		if (livingPlayers < 1)
		{
			throw new ArgumentOutOfRangeException(nameof(livingPlayers));
		}

		return MathF.Min(80f, 20f * livingPlayers);
	}

	public static bool ShieldBlocks(
		float facingDot,
		GameDamageType damageType,
		bool isRaised
	)
	{
		return isRaised && damageType == GameDamageType.Physical
			&& float.IsFinite(facingDot) && facingDot >= 0.5f;
	}

	public static int DueSpawn(float elapsedSeconds, int completedSpawns)
	{
		if (!float.IsFinite(elapsedSeconds) || elapsedSeconds < 0f || completedSpawns < 0 || completedSpawns > 2)
		{
			throw new ArgumentOutOfRangeException(nameof(elapsedSeconds), "Miniboss progress requires a finite round clock and zero to two completed promotions.");
		}

		if (completedSpawns < 1 && elapsedSeconds >= 120f && elapsedSeconds < 150f)
		{
			return 1;
		}

		if (completedSpawns < 2 && elapsedSeconds >= 240f && elapsedSeconds < 270f)
		{
			return 2;
		}

		return 0;
	}

	public static bool ContainsArc(
		float forwardDistance,
		float sideDistance,
		float heightDifference,
		float previousRadius,
		float radius,
		float bodyRadius,
		float collisionHeight
	)
	{
		if (!float.IsFinite(forwardDistance) || !float.IsFinite(sideDistance)
			|| !float.IsFinite(heightDifference) || !float.IsFinite(previousRadius)
			|| !float.IsFinite(radius) || !float.IsFinite(bodyRadius)
			|| !float.IsFinite(collisionHeight) || bodyRadius < 0f || collisionHeight < 0f
			|| previousRadius < ArcStartRadius || radius < previousRadius || radius > ArcRange
			|| MathF.Abs(heightDifference) > collisionHeight)
		{
			return false;
		}

		// Closest point on either swept arc, including its rounded inner/outer tips.
		var distanceSquared = forwardDistance * forwardDistance + sideDistance * sideDistance;
		var distance = MathF.Sqrt(distanceSquared);
		var angle = MathF.Abs(MathF.Atan2(sideDistance, forwardDistance));
		var nearestAngle = Math.Clamp(
			value: angle,
			min: ArcGapHalfDegrees * MathF.PI / 180f,
			max: ArcOuterDegrees * MathF.PI / 180f
		);
		var cosine = MathF.Cos(angle - nearestAngle);
		var nearestRadius = Math.Clamp(
			value: distance * cosine,
			min: previousRadius,
			max: radius
		);
		var separationSquared = distanceSquared + nearestRadius * nearestRadius
			- 2f * distance * nearestRadius * cosine;
		var collisionRadius = bodyRadius + ArcWidth * 0.5f;
		return separationSquared <= collisionRadius * collisionRadius;
	}

	public static float ArcYaw(int arc, float progress)
	{
		if (arc < 0 || arc > 1 || !float.IsFinite(progress) || progress < 0f || progress > 1f)
		{
			throw new ArgumentOutOfRangeException(nameof(arc), "An arc requires side zero or one and progress between zero and one.");
		}

		var sign = arc == 0 ? -1f : 1f;
		return sign * (ArcGapHalfDegrees + (ArcOuterDegrees - ArcGapHalfDegrees) * progress);
	}

	public static float VolleyYaw(int index)
	{
		if (index < 0 || index >= 3)
		{
			throw new ArgumentOutOfRangeException(nameof(index));
		}

		return (index - 1) * VolleySpreadDegrees;
	}
}

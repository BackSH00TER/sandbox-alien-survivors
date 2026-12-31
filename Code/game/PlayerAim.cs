using System;

/// <summary>Cursor aiming math shared by the reticle, laser and bullets so all three stay on one line.</summary>
internal static class PlayerAim
{
	// High enough that letting go of the stick does not flick the aim.
	private const float StickThreshold = 0.4f;
	// Higher responses settle on the stick's direction sooner.
	private const float LightPushResponse = 6f;
	private const float FullPushResponse = 25f;

	/// <summary>Aim assist ignores targets the aim misses by more than this many degrees.</summary>
	public const float MaxAssistMiss = 12f;
	private const float FullAssistMiss = 5f;

	/// <summary>Finds where the cursor ray crosses a horizontal plane.</summary>
	public static bool TryGetPoint(
		Vector3 rayOrigin,
		Vector3 rayDirection,
		float height,
		out Vector3 point
	)
	{
		point = default;
		if (MathF.Abs(rayDirection.z) < 0.0001f)
		{
			return false;
		}

		var distance = (height - rayOrigin.z) / rayDirection.z;
		if (distance < 0f)
		{
			return false;
		}

		point = rayOrigin + rayDirection * distance;
		return true;
	}

	/// <summary>
	/// Turns the aim toward where a stick points. It covers most of a turn quickly, then eases in so stick jitter
	/// does not shake the aim. A light push eases slower for fine aiming, and a stick near the middle leaves the
	/// aim alone.
	/// </summary>
	/// <param name="yaw">Current aim yaw, in degrees.</param>
	/// <param name="stick">Stick position, where +X is screen right and +Y is screen down.</param>
	/// <param name="cameraYaw">Yaw that points up the screen, in degrees.</param>
	/// <param name="maxTurnSpeed">Fastest the aim can turn, in degrees per second.</param>
	/// <param name="deltaTime">Seconds since the last frame.</param>
	public static float TurnTowardStick(
		float yaw,
		Vector2 stick,
		float cameraYaw,
		float maxTurnSpeed,
		float deltaTime
	)
	{
		var push = MathF.Min(stick.Length, 1f);
		if (push < StickThreshold)
		{
			return yaw;
		}

		var stickYaw = cameraYaw + MathF.Atan2(-stick.x, -stick.y) * 180f / MathF.PI;
		var remaining = AngleDifference(from: yaw, to: stickYaw);
		var pushRange = (push - StickThreshold) / (1f - StickThreshold);
		var response = LightPushResponse + (FullPushResponse - LightPushResponse) * pushRange;
		var easedTurn = remaining * EaseFraction(response: response, deltaTime: deltaTime);
		var maxTurn = maxTurnSpeed * deltaTime;
		return yaw + Math.Clamp(
			value: easedTurn,
			min: -maxTurn,
			max: maxTurn
		);
	}

	/// <summary>Shortest signed turn between two yaws, in degrees.</summary>
	public static float AngleDifference(float from, float to)
	{
		return MathF.IEEERemainder(to - from, 360f);
	}

	/// <summary>Fraction of the remaining distance to cover this frame, so easing looks the same at any frame rate.</summary>
	public static float EaseFraction(float response, float deltaTime)
	{
		return 1f - MathF.Exp(-response * deltaTime);
	}

	/// <summary>
	/// Degrees between the aim and the nearest side of a target, or zero when aiming at it. Close targets look
	/// wider, so they are as easy to catch as distant ones.
	/// </summary>
	public static float AssistMiss(
		float angle,
		float targetRadius,
		float distance
	)
	{
		var bodyAngle = MathF.Atan2(targetRadius, distance) * 180f / MathF.PI;
		return MathF.Max(0f, MathF.Abs(angle) - bodyAngle);
	}

	/// <summary>How much aim assist applies, from 1 near a target down to 0 at the edge, so it never grabs suddenly.</summary>
	public static float AssistStrength(float miss)
	{
		var fadeRange = MaxAssistMiss - FullAssistMiss;
		return Math.Clamp(
			value: (MaxAssistMiss - miss) / fadeRange,
			min: 0f,
			max: 1f
		);
	}

	/// <summary>
	/// Finds the yaw, in degrees, that sends a shot from the muzzle through the target. The muzzle turns with the
	/// player and sits to one side, so aiming from the player's center would shoot parallel to the cursor.
	/// </summary>
	/// <param name="targetOffset">Target position relative to the player.</param>
	/// <param name="muzzleOffset">Muzzle position relative to the player, where +X is the aim direction and +Y is left.</param>
	/// <param name="yaw">The resulting yaw in degrees.</param>
	public static bool TryGetYaw(
		Vector3 targetOffset,
		Vector3 muzzleOffset,
		out float yaw
	)
	{
		yaw = 0f;
		var distance = MathF.Sqrt(targetOffset.x * targetOffset.x + targetOffset.y * targetOffset.y);
		if (distance < 0.1f)
		{
			return false;
		}

		// A cursor closer than the muzzle cannot be hit; limit the correction so the player does not spin around it.
		var reach = MathF.Max(muzzleOffset.x, MathF.Abs(muzzleOffset.y) * 2f);
		var correctionDistance = MathF.Max(distance, reach);
		var correction = correctionDistance > 0f ? MathF.Asin(muzzleOffset.y / correctionDistance) : 0f;
		var targetAngle = MathF.Atan2(targetOffset.y, targetOffset.x);
		yaw = (targetAngle - correction) * 180f / MathF.PI;
		return true;
	}

	/// <summary>
	/// Height of the visible shot above its collision path. It starts at the muzzle and meets the path at the cursor.
	/// </summary>
	public static float VisualHeight(
		float muzzleHeight,
		float distance,
		float convergeDistance
	)
	{
		if (convergeDistance <= 0f)
		{
			return 0f;
		}

		var progress = Math.Clamp(
			value: distance / convergeDistance,
			min: 0f,
			max: 1f
		);
		return muzzleHeight * (1f - progress);
	}
}

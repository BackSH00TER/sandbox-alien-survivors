using System;

/// <summary>Cursor aiming math shared by the reticle, laser and bullets so all three stay on one line.</summary>
internal static class PlayerAim
{
	// High enough that letting go of the stick does not flick the aim.
	private const float StickThreshold = 0.4f;
	private const float LightPushSpeed = 0.25f;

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
	/// Turns the aim toward where a stick points. A light push turns slowly for fine aiming, a full push turns at
	/// full speed, and a stick near the middle leaves the aim alone.
	/// </summary>
	/// <param name="yaw">Current aim yaw, in degrees.</param>
	/// <param name="stick">Stick position, where +X is screen right and +Y is screen down.</param>
	/// <param name="cameraYaw">Yaw that points up the screen, in degrees.</param>
	/// <param name="maxTurn">Most the aim can turn at full push this frame, in degrees.</param>
	public static float TurnTowardStick(
		float yaw,
		Vector2 stick,
		float cameraYaw,
		float maxTurn
	)
	{
		var push = MathF.Min(stick.Length, 1f);
		if (push < StickThreshold)
		{
			return yaw;
		}

		var stickYaw = cameraYaw + MathF.Atan2(-stick.x, -stick.y) * 180f / MathF.PI;
		var remaining = MathF.IEEERemainder(stickYaw - yaw, 360f);
		var pushRange = (push - StickThreshold) / (1f - StickThreshold);
		var turn = maxTurn * (LightPushSpeed + (1f - LightPushSpeed) * pushRange);
		return yaw + Math.Clamp(
			value: remaining,
			min: -turn,
			max: turn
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

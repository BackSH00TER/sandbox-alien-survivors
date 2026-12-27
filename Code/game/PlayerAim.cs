using System;

/// <summary>Cursor aiming math shared by the reticle, laser and bullets so all three stay on one line.</summary>
internal static class PlayerAim
{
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

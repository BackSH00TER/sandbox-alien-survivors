using System;

internal static class PlayerAimTests
{
	internal static void Points()
	{
		var origin = new Vector3(
			x: 0f,
			y: 0f,
			z: 136f
		);
		var direction = new Vector3(
			x: 1f,
			y: 0.5f,
			z: -1f
		);
		var found = PlayerAim.TryGetPoint(
			rayOrigin: origin,
			rayDirection: direction,
			height: 36f,
			point: out var point
		);
		var expected = new Vector3(
			x: 100f,
			y: 50f,
			z: 36f
		);
		Check(found && (point - expected).Length < 0.001f, "The aim point must be where the cursor ray meets the bullet plane.");

		var foundBehind = PlayerAim.TryGetPoint(
			rayOrigin: origin,
			rayDirection: -direction,
			height: 36f,
			point: out _
		);
		var foundLevel = PlayerAim.TryGetPoint(
			rayOrigin: origin,
			rayDirection: Vector3.Forward,
			height: 36f,
			point: out _
		);
		Check(!foundBehind && !foundLevel, "Rays that never reach the bullet plane must be rejected.");
	}

	internal static void Convergence()
	{
		foreach (var lateral in new[] { -12f, -4f, 0f, 9f })
		{
			var muzzle = new Vector3(
				x: 30f,
				y: lateral,
				z: 50f
			);
			for (var angle = -180f; angle < 180f; angle += 15f)
			{
				foreach (var distance in new[] { 45f, 150f, 600f })
				{
					var target = Rotation.FromYaw(angle).Forward * distance;
					var found = PlayerAim.TryGetYaw(
						targetOffset: target,
						muzzleOffset: muzzle,
						yaw: out var yaw
					);
					var aim = Rotation.FromYaw(yaw);
					var muzzleToTarget = aim.Inverse * target - muzzle;
					Check(found && MathF.Abs(muzzleToTarget.y) < 0.01f, "The shot line must pass through the cursor.");
					Check(muzzleToTarget.x > 0f, "The cursor must be in front of the muzzle.");
				}
			}
		}
	}

	internal static void CloseRange()
	{
		var muzzle = new Vector3(
			x: 30f,
			y: -8f,
			z: 50f
		);
		var foundCenter = PlayerAim.TryGetYaw(
			targetOffset: Vector3.Zero,
			muzzleOffset: muzzle,
			yaw: out _
		);
		Check(!foundCenter, "A cursor on the player has no direction.");

		for (var distance = 1f; distance <= 60f; distance++)
		{
			var found = PlayerAim.TryGetYaw(
				targetOffset: Vector3.Forward * distance,
				muzzleOffset: muzzle,
				yaw: out var yaw
			);
			Check(found && float.IsFinite(yaw) && MathF.Abs(yaw) < 16f, "A close cursor must not spin the player.");
		}
	}

	internal static void Stick()
	{
		var directions = new (Vector2 Stick, float Yaw)[]
		{
			(new Vector2(0f, -1f), 0f),
			(new Vector2(-1f, 0f), 90f),
			(new Vector2(1f, 0f), -90f),
			(new Vector2(0.7f, 0.7f), -135f)
		};
		foreach (var (stick, expected) in directions)
		{
			var yaw = Turn(
				yaw: 10f,
				stick: stick,
				maxTurn: 360f
			);
			Near(yaw, expected);
		}

		var up = new Vector2(0f, -1f);
		var rotated = PlayerAim.TurnTowardStick(
			yaw: 0f,
			stick: up,
			cameraYaw: 90f,
			maxTurn: 360f
		);
		Near(rotated, 90f);
	}

	internal static void StickSpeed()
	{
		var left = new Vector2(-1f, 0f);
		var full = Turn(
			yaw: 0f,
			stick: left,
			maxTurn: 10f
		);
		Near(full, 10f);
		var light = Turn(
			yaw: 0f,
			stick: left * 0.5f,
			maxTurn: 10f
		);
		Check(light > 0f && light < full * 0.5f, "A light push must turn slower than a full push.");
		var resting = Turn(
			yaw: 25f,
			stick: left * 0.3f,
			maxTurn: 10f
		);
		Near(resting, 25f);
		// From 170 to -135 the short way is 55 degrees forward, past 180.
		var wrapped = Turn(
			yaw: 170f,
			stick: new Vector2(0.7f, 0.7f),
			maxTurn: 10f
		);
		Check(wrapped > 170f, "The aim must turn the short way around.");
	}

	private static float Turn(
		float yaw,
		Vector2 stick,
		float maxTurn
	)
	{
		return PlayerAim.TurnTowardStick(
			yaw: yaw,
			stick: stick,
			cameraYaw: 0f,
			maxTurn: maxTurn
		);
	}

	internal static void VisualHeights()
	{
		Near(Height(0f), 14f);
		Near(Height(100f), 7f);
		Near(Height(200f), 0f);
		Near(Height(500f), 0f);
		var levelShot = PlayerAim.VisualHeight(
			muzzleHeight: 14f,
			distance: 0f,
			convergeDistance: 0f
		);
		Near(levelShot, 0f);
	}

	private static float Height(float distance)
	{
		return PlayerAim.VisualHeight(
			muzzleHeight: 14f,
			distance: distance,
			convergeDistance: 200f
		);
	}

	private static void Near(float actual, float expected)
	{
		Check(MathF.Abs(actual - expected) < 0.001f, $"Expected {expected}, got {actual}.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

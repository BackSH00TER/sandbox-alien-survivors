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
				seconds: 1f
			);
			Near(yaw, expected);
		}

		var up = new Vector2(0f, -1f);
		var rotated = PlayerAim.TurnTowardStick(
			yaw: 0f,
			stick: up,
			cameraYaw: 90f,
			maxTurnSpeed: 900f,
			deltaTime: 1f
		);
		Near(rotated, 90f);
	}

	internal static void StickSpeed()
	{
		var left = new Vector2(-1f, 0f);
		var full = Turn(
			yaw: 0f,
			stick: left,
			seconds: 0.01f
		);
		Near(full, 9f);
		var light = Turn(
			yaw: 0f,
			stick: left * 0.5f,
			seconds: 0.01f
		);
		Check(light > 0f && light < full, "A light push must turn slower than a full push.");
		var resting = Turn(
			yaw: 25f,
			stick: left * 0.3f,
			seconds: 0.01f
		);
		Near(resting, 25f);
		// From 170 to -135 the short way is 55 degrees forward, past 180.
		var wrapped = Turn(
			yaw: 170f,
			stick: new Vector2(0.7f, 0.7f),
			seconds: 0.01f
		);
		Check(wrapped > 170f, "The aim must turn the short way around.");
		var jitter = Turn(
			yaw: 89f,
			stick: left,
			seconds: 1f / 60f
		);
		Check(jitter > 89f && jitter < 89.5f, "Small stick jitter must be smoothed.");
	}

	internal static void StickFrameRate()
	{
		foreach (var frameRate in new[] { 30, 60, 144 })
		{
			var yaw = 0f;
			for (var frame = 0; frame < frameRate * 0.4f; frame++)
			{
				yaw = Turn(
					yaw: yaw,
					stick: new Vector2(0.05f, 1f),
					seconds: 1f / frameRate
				);
			}

			var remaining = PlayerAim.AngleDifference(from: yaw, to: 180f);
			Check(MathF.Abs(remaining) < 5f, $"A half turn must finish within 0.4 seconds at {frameRate} fps.");
		}
	}

	internal static void Assist()
	{
		Near(PlayerAim.AssistStrength(0f), 1f);
		Near(PlayerAim.AssistStrength(PlayerAim.MaxAssistMiss), 0f);
		var closeMiss = Miss(angle: 14f, distance: 60f);
		var farMiss = Miss(angle: 14f, distance: 600f);
		Check(closeMiss == 0f && farMiss > PlayerAim.MaxAssistMiss, "A close target must look wider than a distant one.");

		// Pushing the stick further from a target must always move the aim further from it, or the aim would stick.
		var previousError = 0f;
		for (var angle = 0.5f; angle <= 40f; angle += 0.5f)
		{
			var miss = Miss(angle: angle, distance: 200f);
			var error = angle * (1f - PlayerAim.AssistStrength(miss) * 0.75f);
			Check(error > previousError, "Aim assist must never trap the aim.");
			previousError = error;
		}
	}

	private static float Miss(float angle, float distance)
	{
		return PlayerAim.AssistMiss(
			angle: angle,
			targetRadius: 16f,
			distance: distance
		);
	}

	private static float Turn(
		float yaw,
		Vector2 stick,
		float seconds
	)
	{
		return PlayerAim.TurnTowardStick(
			yaw: yaw,
			stick: stick,
			cameraYaw: 0f,
			maxTurnSpeed: 900f,
			deltaTime: seconds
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

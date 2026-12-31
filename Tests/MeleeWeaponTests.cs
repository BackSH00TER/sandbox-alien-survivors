using System;

internal static class MeleeWeaponTests
{
	internal static void Arc()
	{
		CheckDirection(
			forwardYaw: 0f,
			targetYaw: 40f,
			expectedYaw: 40f
		);
		CheckDirection(
			forwardYaw: 0f,
			targetYaw: 90f,
			expectedYaw: 60f
		);
		CheckDirection(
			forwardYaw: 0f,
			targetYaw: -170f,
			expectedYaw: -60f
		);
		CheckDirection(
			forwardYaw: 170f,
			targetYaw: -170f,
			expectedYaw: -170f
		);
		var direction = MeleeArc.ClosestDirection(
			forward: Vector3.Forward,
			targetOffset: Vector3.Up * 30f,
			swingDegrees: 120f
		);
		Check(direction == Vector3.Forward, "A target at the player's own position must use the aim direction.");
	}

	internal static void BonusBullets()
	{
		Check(MeleeArc.SwingDegrees(baseDegrees: 130f, bonusBullets: 0) == 130f, "No bonus must keep the weapon's own arc.");
		Check(MeleeArc.SwingDegrees(baseDegrees: 130f, bonusBullets: 2) == 190f, "Each bonus bullet must widen the arc.");
		Check(MeleeArc.SwingDegrees(baseDegrees: 130f, bonusBullets: 50) == 360f, "The arc must stop at a full circle.");
	}

	internal static void Swing()
	{
		var swing = new WeaponSwing();
		CheckPose(
			actual: swing.At(5f),
			expected: WeaponSwing.Stance,
			message: "A weapon that has not swung must rest in the stance."
		);
		swing.Start(time: 5f, attackInterval: 1f);
		var contact = swing.At(5f + WeaponSwing.MaximumDuration * WeaponSwing.ContactTime);
		Check(MathF.Abs(contact.WeaponYaw) < 0.1f && MathF.Abs(contact.WeaponPitch) < 0.1f, "The weapon must be level on the aim at contact.");
		Check(contact.TorsoYaw > 0f, "The torso must lead the weapon through contact.");
		CheckPose(
			actual: swing.At(5f + WeaponSwing.MaximumDuration + 0.01f),
			expected: WeaponSwing.Stance,
			message: "The weapon must return to the stance."
		);

		var previous = WeaponSwing.Evaluate(progress: 0.07f, startPose: WeaponSwing.Stance);
		for (var step = 8; step <= 100; step++)
		{
			var pose = WeaponSwing.Evaluate(progress: step / 100f, startPose: WeaponSwing.Stance);
			Check(pose.WeaponYaw >= previous.WeaponYaw - 0.01f, "The weapon must keep turning the same way after loading back.");
			previous = pose;
		}
	}

	internal static void InterruptedSwing()
	{
		var swing = new WeaponSwing();
		var time = 10f;
		for (var attack = 0; attack < 40; attack++)
		{
			var before = swing.At(time);
			swing.Start(time: time, attackInterval: 0.1f);
			CheckPose(
				actual: swing.At(time),
				expected: before,
				message: "Swinging again early must not make the weapon jump."
			);
			time += 0.003f * attack;
		}
	}

	private static void CheckPose(
		MeleePose actual,
		MeleePose expected,
		string message
	)
	{
		var yawDifference = MathF.IEEERemainder(actual.WeaponYaw - expected.WeaponYaw, 360f);
		var matches = (actual.Grip - expected.Grip).Length < 0.01f
			&& MathF.Abs(actual.TorsoYaw - expected.TorsoYaw) < 0.01f
			&& MathF.Abs(actual.WeaponPitch - expected.WeaponPitch) < 0.01f
			&& MathF.Abs(yawDifference) < 0.01f;
		Check(matches, message);
	}

	private static void CheckDirection(
		float forwardYaw,
		float targetYaw,
		float expectedYaw
	)
	{
		var forward = Direction(forwardYaw);
		var target = Direction(targetYaw);
		var expected = Direction(expectedYaw);
		var direction = MeleeArc.ClosestDirection(
			forward: forward,
			targetOffset: target * 80f + Vector3.Up * 20f,
			swingDegrees: 120f
		);
		Check((direction - expected).Length < 0.001f, $"A target at {targetYaw} degrees must be tested at {expectedYaw} degrees.");
	}

	private static Vector3 Direction(float yaw)
	{
		var radians = yaw * MathF.PI / 180f;
		return new Vector3(
			x: MathF.Cos(radians),
			y: MathF.Sin(radians),
			z: 0f
		);
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new Exception(message);
		}
	}
}

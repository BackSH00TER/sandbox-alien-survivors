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
		Check(swing.Angle(5f) == 0f, "A weapon that has not swung must rest on the aim.");
		swing.Start(time: 5f, attackInterval: 1f);
		var windupTime = 5f + WeaponSwing.MaximumDuration * WeaponSwing.WindupEnd;
		var sweepTime = 5f + WeaponSwing.MaximumDuration * WeaponSwing.SweepEnd;
		Check(MathF.Abs(swing.Angle(windupTime) + WeaponSwing.SweepDegrees) < 0.1f, "The windup must reach the right side.");
		Check(MathF.Abs(swing.Angle(sweepTime) - WeaponSwing.SweepDegrees) < 0.1f, "The sweep must reach the left side.");
		Check(swing.Angle(5f + WeaponSwing.MaximumDuration + 0.01f) == 0f, "The weapon must return to the aim.");

		var time = 10f;
		for (var attack = 0; attack < 20; attack++)
		{
			var before = swing.Angle(time);
			swing.Start(time: time, attackInterval: 0.1f);
			Check(MathF.Abs(swing.Angle(time) - before) < 0.001f, "Swinging again early must not make the weapon jump.");
			time += 0.07f;
		}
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

using System;

internal static class MinibossAttackTests
{
	public static void Promotions()
	{
		Check(MinibossAttackRules.DueSpawn(119.99f, 0) == 0, "Opening normal spawns must stay ordinary.");
		Check(MinibossAttackRules.DueSpawn(120f, 0) == 1, "The first promotion starts at two minutes.");
		Check(MinibossAttackRules.DueSpawn(149.99f, 0) == 1, "A full enemy cap may delay a promotion within its window.");
		Check(MinibossAttackRules.DueSpawn(150f, 0) == 0, "Expired promotions must not pile up.");
		Check(MinibossAttackRules.DueSpawn(120f, 1) == 0, "A resumed host must not repeat the first promotion.");
		Check(MinibossAttackRules.DueSpawn(239.99f, 1) == 0, "The second promotion cannot arrive early.");
		Check(MinibossAttackRules.DueSpawn(240f, 1) == 2, "The second promotion starts at four minutes.");
		Check(MinibossAttackRules.DueSpawn(240f, 0) == 2, "Skipping the first window must not replay its attack type.");
		Check(MinibossAttackRules.DueSpawn(269.99f, 1) == 2, "The second window remains open before the boss reservation.");
		foreach (var elapsed in new[] { 270f, 300f, 330f, 600f })
		{
			Check(MinibossAttackRules.DueSpawn(elapsed, 0) == 0, "No catch-up miniboss may enter the reserved boss window or post-boss round.");
		}

		Check(MinibossAttackRules.DueSpawn(240f, 2) == 0, "A completed second promotion cannot repeat, even if its enemy died.");
		ExpectInvalid(() => MinibossAttackRules.DueSpawn(float.NaN, 0));
		ExpectInvalid(() => MinibossAttackRules.DueSpawn(120f, -1));
	}

	public static void ArcFootprint()
	{
		var cases = new (float Distance, float Yaw, float Height, float Previous, float Radius, bool Expected, string Message)[]
		{
			(160f, 45f, 0f, 160f, 160f, true, "The right curved wave hits a player's body."),
			(160f, -45f, 0f, 160f, 160f, true, "The left curved wave hits symmetrically."),
			(160f, 0f, 0f, 160f, 160f, false, "A full-size player fits inside the central gap."),
			(80f, 0f, 0f, 80f, 80f, false, "The starting gap is passable."),
			(160f, 95f, 0f, 160f, 160f, false, "Players outside the side of the wave are safe."),
			(160f, 180f, 0f, 160f, 160f, false, "The wave does not hit behind the enemy."),
			(160f, 45f, 36f, 160f, 160f, true, "Positive height tolerance is inclusive."),
			(160f, 45f, -36f, 160f, 160f, true, "Negative height tolerance is inclusive."),
			(160f, 45f, 36.01f, 160f, 160f, false, "The wave does not hit another floor."),
			(float.NaN, 45f, 0f, 160f, 160f, false, "Invalid positions cannot hit."),
			(200f, 45f, 0f, 100f, 300f, true, "Frame hitches cannot skip a player between wave fronts."),
			(100f, 45f, 0f, 160f, 170f, false, "A passed wave does not hit a player behind it."),
			(160f, 15f, 0f, 160f, 160f, true, "A body clipping an inner tip is hit."),
			(160f, 9f, 0f, 160f, 160f, false, "Inner tips preserve body clearance in the gap."),
			(160f, 45f, 0f, 181f, 181f, true, "Body radius and visible wave thickness extend the radial edge."),
			(160f, 45f, 0f, 183f, 183f, false, "Players beyond the radial collision width are safe.")
		};
		foreach (var item in cases)
		{
			var contains = ArcContains(
				distance: item.Distance,
				yaw: item.Yaw,
				heightDifference: item.Height,
				previousRadius: item.Previous,
				radius: item.Radius
			);
			Check(contains == item.Expected, item.Message);
		}
		var leftTip = MinibossAttackRules.ArcYaw(0, 0f);
		var rightTip = MinibossAttackRules.ArcYaw(1, 0f);
		Check(leftTip < 0f && rightTip == -leftTip, "Two separate visible arcs leave a symmetric gap.");
		Check(MinibossAttackRules.ArcYaw(0, 1f) == -MinibossAttackRules.ArcYaw(1, 1f),
			"The outer ends of the curves remain symmetric.");
		ExpectInvalid(() => MinibossAttackRules.ArcYaw(2, 0f));
		ExpectInvalid(() => MinibossAttackRules.ArcYaw(0, float.NaN));
	}

	public static void VolleyLanes()
	{
		var left = MinibossAttackRules.VolleyYaw(0);
		var middle = MinibossAttackRules.VolleyYaw(1);
		var right = MinibossAttackRules.VolleyYaw(2);
		Check(left < middle && middle < right && middle == 0f && left == -right,
			"Three committed rays must be distinct and symmetric around the locked target direction.");
		var halfGapRadians = (right - middle) * 0.5f * MathF.PI / 180f;
		var clearanceAt160Units = MathF.Sin(halfGapRadians) * 160f;
		Check(clearanceAt160Units > 16f + 6f, "A standard player must fit between adjacent six-unit projectiles at 160 units.");
		ExpectInvalid(() => MinibossAttackRules.VolleyYaw(-1));
		ExpectInvalid(() => MinibossAttackRules.VolleyYaw(3));
	}

	public static void RosterSelection()
	{
		var selected = new System.Collections.Generic.HashSet<MinibossAttackKind>();
		for (var seed = 0; seed < 49; seed++)
		{
			var bytes = new byte[16];
			bytes[0] = (byte)seed;
			var roundId = new Guid(bytes);
			var first = MinibossAttackRules.PromotionKind(roundId, 1);
			var second = MinibossAttackRules.PromotionKind(roundId, 2);
			Check(first != second, "A round cannot promote the same miniboss twice.");
			Check(first == MinibossAttackRules.PromotionKind(roundId, 1)
				&& second == MinibossAttackRules.PromotionKind(roundId, 2),
				"Promotion types survive a host resume without new random draws.");
			selected.Add(first);
			selected.Add(second);
		}

		Check(selected.SetEquals(Enum.GetValues<MinibossAttackKind>()), "Every approved kind can appear in the two-opportunity roster.");
		ExpectInvalid(() => MinibossAttackRules.PromotionKind(Guid.Empty, 0));
		ExpectInvalid(() => MinibossAttackRules.PromotionKind(Guid.Empty, 3));
	}

	public static void EscapeAndShieldRules()
	{
		Check(!MinibossAttackRules.ShouldTeleport(0.71f, 0), "The first escape cannot start above seventy percent health.");
		Check(MinibossAttackRules.ShouldTeleport(0.7f, 0), "The first escape begins at seventy percent.");
		Check(!MinibossAttackRules.ShouldTeleport(0.36f, 1), "The second escape cannot repeat at the first threshold.");
		Check(MinibossAttackRules.ShouldTeleport(0.35f, 1), "The second escape begins at thirty-five percent.");
		Check(!MinibossAttackRules.ShouldTeleport(0.1f, 2), "A hunter has at most two escapes.");
		Check(!MinibossAttackRules.ShouldTeleport(0f, 0)
			&& !MinibossAttackRules.ShouldTeleport(float.NaN, 0), "Dead or invalid hunters cannot escape.");
		Check(MinibossAttackRules.ExtractionInterruptDamage(1) == 20f
			&& MinibossAttackRules.ExtractionInterruptDamage(2) == 40f
			&& MinibossAttackRules.ExtractionInterruptDamage(10) == 80f,
			"Extraction interruptions scale with living players but remain bounded.");
		ExpectInvalid(() => MinibossAttackRules.ExtractionInterruptDamage(0));
		Check(MinibossAttackRules.ShieldBlocks(
			facingDot: 0.5f,
			damageType: GameDamageType.Physical,
			isRaised: true
		), "A raised shield covers its inclusive frontal arc.");
		Check(!MinibossAttackRules.ShieldBlocks(
			facingDot: 0.49f,
			damageType: GameDamageType.Physical,
			isRaised: true
		), "Flanking gets around the shield.");
		Check(!MinibossAttackRules.ShieldBlocks(
			facingDot: 1f,
			damageType: GameDamageType.Explosive,
			isRaised: true
		), "Explosions counter frontal shielding.");
		Check(!MinibossAttackRules.ShieldBlocks(
			facingDot: 1f,
			damageType: GameDamageType.Physical,
			isRaised: false
		), "Windup and recovery expose the shield bearer.");
	}

	private static bool ArcContains(
		float distance,
		float yaw,
		float heightDifference,
		float previousRadius = 160f,
		float radius = 160f
	)
	{
		var radians = yaw * MathF.PI / 180f;
		return MinibossAttackRules.ContainsArc(
			forwardDistance: distance * MathF.Cos(radians),
			sideDistance: distance * MathF.Sin(radians),
			heightDifference: heightDifference,
			previousRadius: previousRadius,
			radius: radius,
			bodyRadius: 16f,
			collisionHeight: 36f
		);
	}

	private static void ExpectInvalid(Action action)
	{
		try
		{
			action();
		}
		catch (ArgumentOutOfRangeException)
		{
			return;
		}

		throw new Exception("Invalid miniboss state must be rejected explicitly.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new Exception(message);
		}
	}
}

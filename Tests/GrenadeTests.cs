using System;
using System.Collections.Generic;
using System.Linq;

internal static class GrenadeTests
{
	internal static void Catalog()
	{
		var kinds = Enum.GetValues<GrenadeKind>();
		var catalogKinds = GameGrenadeCatalog.All.Select(grenade => grenade.Id);
		Check(condition: catalogKinds.SequenceEqual(kinds), message: "Every grenade kind needs exactly one definition.");
		foreach (var grenade in GameGrenadeCatalog.All)
		{
			Check(
				condition: grenade.Damage > 0f && grenade.BlastRadius > 0f && grenade.FuseSeconds > 0f && grenade.MaxCarried > 0,
				message: "Grenade stats must be positive."
			);
		}

		var frag = GameGrenadeCatalog.Get(GrenadeKind.Frag);
		var sticky = GameGrenadeCatalog.Get(GrenadeKind.Sticky);
		Check(condition: sticky.Sticks && !frag.Sticks, message: "Only the sticky grenade may stick.");
		Check(
			condition: sticky.Damage > frag.Damage && sticky.BlastRadius < frag.BlastRadius,
			message: "Stickies trade area for damage."
		);

		var counts = new Dictionary<GrenadeKind, int> { [GrenadeKind.Frag] = 1, [GrenadeKind.Sticky] = 1 };
		Check(condition: Usable(GrenadeKind.Sticky, counts) == GrenadeKind.Sticky, message: "The selected kind must be used while carried.");
		counts[GrenadeKind.Sticky] = 0;
		Check(condition: Usable(GrenadeKind.Sticky, counts) == GrenadeKind.Frag, message: "An empty kind must fall back to the other.");
		counts[GrenadeKind.Frag] = 0;
		Check(condition: Usable(GrenadeKind.Sticky, counts) == null, message: "No grenades must mean no throw.");
	}

	internal static void Throws()
	{
		var origin = new Vector3(
			x: 10f,
			y: -20f,
			z: 56f
		);
		foreach (var distance in new[] { 0f, 40f, 300f, 600f })
		{
			var target = origin + new Vector3(
				x: 0f,
				y: distance,
				z: -56f
			);
			var velocity = GrenadeFlight.LaunchVelocity(origin: origin, target: target);
			var position = origin;
			var closest = float.MaxValue;
			for (var step = 0; step < 200; step++)
			{
				position = GrenadeFlight.Step(
					position: position,
					velocity: ref velocity,
					seconds: 0.01f
				);
				closest = MathF.Min(closest, position.Distance(target));
			}

			Check(condition: closest < 6f, message: "An unobstructed throw must pass through its target.");
		}

		var farTarget = origin + Vector3.Forward * 5000f;
		var clamped = GrenadeFlight.ClampTarget(origin: origin, target: farTarget.WithZ(0f));
		var clampedDistance = (clamped - origin).WithZ(0f).Length;
		Check(
			condition: MathF.Abs(clampedDistance - GrenadeFlight.MaxThrowDistance) < 0.01f && clamped.z == 0f,
			message: "Long throws must stop at the maximum distance and keep the target height."
		);
	}

	internal static void Bounces()
	{
		var falling = new Vector3(
			x: 300f,
			y: 0f,
			z: -400f
		);
		var bounced = GrenadeFlight.Bounce(velocity: falling, normal: Vector3.Up);
		Check(
			condition: bounced.z > 0f && bounced.x > 0f && bounced.Length < falling.Length,
			message: "A floor bounce must reverse the fall and lose speed."
		);
		var wall = GrenadeFlight.Bounce(velocity: falling, normal: Vector3.Backward);
		Check(condition: wall.x < 0f, message: "A wall must send the grenade back.");
		var slow = GrenadeFlight.Bounce(velocity: Vector3.Down * 50f, normal: Vector3.Up);
		Check(condition: slow == Vector3.Zero, message: "A slow grenade on the floor must come to rest.");
		var leaving = GrenadeFlight.Bounce(velocity: Vector3.Up * 50f, normal: Vector3.Up);
		Check(condition: leaving == Vector3.Up * 50f, message: "A grenade already leaving a surface must keep its velocity.");
	}

	internal static void Pickups()
	{
		foreach (var item in GameLootCatalog.All.Where(item => item.Effect == LootEffect.Grenade))
		{
			var kind = item.Id == LootKind.StickyGrenade ? GrenadeKind.Sticky : GrenadeKind.Frag;
			var maximum = GameGrenadeCatalog.Get(kind).MaxCarried;
			var collector = new Collector();
			collector.Counts[kind] = maximum - 1;
			Check(condition: item.CanCollect(collector, item.Amount), message: "A player with room for one grenade must collect.");
			Check(
				condition: item.Collect(collector, item.Amount) && collector.Counts[kind] == maximum - 1 + item.Amount,
				message: "A pickup must grant its own grenade kind."
			);
			collector.Counts[kind] = maximum;
			Check(condition: !item.CanCollect(collector, item.Amount), message: "A full player must leave the pickup.");
			collector.Counts[kind] = 0;
			collector.IsRoundOver = true;
			Check(condition: !item.CanCollect(collector, item.Amount), message: "Grenades cannot be collected after the round.");
		}
	}

	private static GrenadeKind? Usable(GrenadeKind selected, Dictionary<GrenadeKind, int> counts)
	{
		return GameGrenadeCatalog.Usable(selected: selected, getCount: kind => counts[kind]);
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}

	private sealed class Collector : ILootCollector
	{
		public Dictionary<GrenadeKind, int> Counts { get; } = new();
		public float Health => 100f;
		public float MaxHealth => 100f;
		public int Armor => 0;
		public int RerollDice => 0;
		public float HealthPickupMultiplier => 1f;
		public float ArmorPickupMultiplier => 1f;
		public bool IsRoundOver { get; set; }
		public bool HasDeadTeammate => false;

		public bool RestoreHealth(float amount)
		{
			return false;
		}

		public bool AddArmor(int amount)
		{
			return false;
		}

		public bool AddRerollDice(int amount)
		{
			return false;
		}

		public bool FireReviveFlare()
		{
			return false;
		}

		public int GrenadeCount(GrenadeKind kind)
		{
			return Counts.GetValueOrDefault(kind);
		}

		public bool AddGrenades(GrenadeKind kind, int amount)
		{
			Counts[kind] = GrenadeCount(kind) + amount;
			return true;
		}
	}
}

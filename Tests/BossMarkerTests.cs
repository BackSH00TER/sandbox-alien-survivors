using System;
using Sandbox;

internal static class BossMarkerTests
{
	private static readonly Guid PlayerId = new("00000000-0000-0000-0000-000000000001");
	private static readonly Guid FirstId = new("00000000-0000-0000-0000-000000000002");
	private static readonly Guid SecondId = new("00000000-0000-0000-0000-000000000003");

	public static void CurrentBoss()
	{
		var nearby = Target(FirstId, Vector3.Forward * 40f);
		var scheduled = Target(SecondId, Vector3.Forward * 4000f);
		var candidates = new[] { nearby, scheduled };
		var selected = Select(candidates, scheduled.Id);
		Check(selected?.Id == scheduled.Id, "The living scheduled boss must beat a nearer debug-spawned boss.");
		Array.Reverse(candidates);
		var reversedSelection = Select(candidates, scheduled.Id);
		Check(reversedSelection?.Id == scheduled.Id, "Scheduled selection must not depend on enumeration order.");
		var fallback = Select(candidates);
		Check(fallback?.Id == nearby.Id, "Without a scheduled boss, select the nearest living boss.");
		var unavailableId = Guid.NewGuid();
		var unavailableSelection = Select(candidates, unavailableId);
		Check(unavailableSelection?.Id == nearby.Id, "An unavailable scheduled boss must not prevent a fallback.");
	}

	public static void DeterministicFallback()
	{
		var firstPosition = Vector3.Forward * 100f + Vector3.Up * 900f;
		var first = Target(FirstId, firstPosition);
		var second = Target(SecondId, Vector3.Backward * 100f);
		var candidates = new[] { second, first };
		var selected = Select(candidates);
		Check(selected?.Id == FirstId, "Equidistant bosses use stable object IDs, ignoring height.");
		Array.Reverse(candidates);
		var reversedSelection = Select(candidates);
		Check(reversedSelection?.Id == FirstId, "Tie-breaking must be independent of enumeration order.");
		var movedOrigin = Vector3.Backward * 90f;
		var movedSelection = BossMarkerRules.SelectTarget(
			candidates: candidates,
			currentBossId: null,
			playerId: PlayerId,
			origin: movedOrigin,
			roundInProgress: true
		);
		Check(movedSelection?.Id == SecondId, "Fallback selection must follow the local player's current position.");
	}

	public static void Lifecycle()
	{
		var boss = Target(FirstId, Vector3.Forward * 400f);
		var absent = Select([]);
		Check(absent == null, "Before spawn or after destruction there is no marker.");
		var spawned = Select([boss]);
		Check(spawned?.Id == FirstId, "A new living boss must appear immediately.");
		var dead = Select([boss with { Health = 0f }], FirstId);
		Check(dead == null, "Death must clear even the scheduled boss.");
		var overkill = Select([boss with { Health = -1f }]);
		Check(overkill == null, "Overkill must remain hidden.");
		var disabled = Select([boss with { Active = false }]);
		Check(disabled == null, "Disabled bosses must remain hidden.");
		var roundEnded = Select([boss], roundInProgress: false);
		Check(roundEnded == null, "Lobby or round end must hide a still-living boss.");
		var removed = Select([], FirstId);
		Check(removed == null, "A stale scheduled ID must not retain the old position.");
		var replacement = Target(SecondId, Vector3.Backward * 800f);
		var replaced = Select([replacement], FirstId);
		Check(replaced?.Position == replacement.Position, "Replacement must use the new boss position.");
		var fallback = Select(new[] { boss with { Health = 0f }, replacement }, FirstId);
		Check(fallback?.Id == SecondId, "A dead scheduled boss must not suppress a different living boss.");
		var self = Select([boss with { Id = PlayerId }]);
		Check(self == null, "Never target the local player's own object.");
	}

	public static void InvalidTargets()
	{
		var boss = Target(FirstId, Vector3.Zero);
		foreach (float health in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
		{
			var invalid = Select([boss with { Health = health }]);
			Check(invalid == null, "Invalid health must not produce a living target.");
		}

		foreach (var position in new[]
		{
			new Vector3 { x = float.NaN },
			new Vector3 { y = float.PositiveInfinity },
			new Vector3 { z = float.NaN }
		})
		{
			var invalid = Select([boss with { Position = position }]);
			Check(invalid == null, "Invalid positions must not leak into UI styles.");
		}
	}

	private static BossMarkerTarget Target(Guid id, Vector3 position)
	{
		return new BossMarkerTarget(
			Id: id,
			Position: position,
			Active: true,
			Health: 1000f
		);
	}

	private static BossMarkerTarget? Select(
		BossMarkerTarget[] candidates,
		Guid? currentBossId = null,
		bool roundInProgress = true
	)
	{
		return BossMarkerRules.SelectTarget(
			candidates: candidates,
			currentBossId: currentBossId,
			playerId: PlayerId,
			origin: Vector3.Zero,
			roundInProgress: roundInProgress
		);
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

using System;
using System.Linq;

internal static class ExtractionTests
{
	public static void Checklist()
	{
		for (var phase = ExtractionPhase.Rescue; phase <= ExtractionPhase.Boarding; phase++)
		{
			for (var objective = ExtractionPhase.Rescue; objective <= ExtractionPhase.Boarding; objective++)
			{
				var state = ExtractionRules.ObjectiveState(
					objective: objective,
					phase: phase,
					departurePhase: ExtractionPhase.Boarding,
					outcome: ExtractionOutcome.Failed
				);
				var expected = ExtractionObjectiveState.Upcoming;
				if (objective < phase)
				{
					expected = ExtractionObjectiveState.Complete;
				}
				else if (objective == phase)
				{
					expected = ExtractionObjectiveState.Current;
				}

				Check(state == expected, "Live or reset snapshots must highlight only their current objective, not stale departure state.");
			}
		}
	}

	public static void ChecklistDeparture()
	{
		foreach (var outcome in new[] { ExtractionOutcome.Complete, ExtractionOutcome.Partial })
		{
			var state = ExtractionRules.ObjectiveState(
				objective: ExtractionPhase.Boarding,
				phase: ExtractionPhase.Departed,
				departurePhase: ExtractionPhase.Boarding,
				outcome: outcome
			);
			Check(state == ExtractionObjectiveState.Complete, "Both full and partial escapes complete the Extract task.");
		}

		foreach (var stoppedPhase in new[] { ExtractionPhase.Rescue, ExtractionPhase.Relay, ExtractionPhase.Inbound, ExtractionPhase.Boarding })
		{
			for (var objective = ExtractionPhase.Rescue; objective <= ExtractionPhase.Boarding; objective++)
			{
				var state = ExtractionRules.ObjectiveState(
					objective: objective,
					phase: ExtractionPhase.Departed,
					departurePhase: stoppedPhase,
					outcome: ExtractionOutcome.Failed
				);
				var expected = ExtractionObjectiveState.Upcoming;
				if (objective < stoppedPhase)
				{
					expected = ExtractionObjectiveState.Complete;
				}
				else if (objective == stoppedPhase)
				{
					expected = ExtractionObjectiveState.Failed;
				}

				Check(state == expected, "A late-joined failed result must retain completed work without claiming unfinished tasks succeeded.");
			}
		}
	}

	public static void Relay()
	{
		var progress = ExtractionRules.RelayProgress(
			current: 0f,
			delta: 2f,
			duration: 8f,
			working: false
		);
		Check(progress == 0f, "A nearby player alone must not silently complete the relay.");
		progress = ExtractionRules.RelayProgress(
			current: progress,
			delta: 2f,
			duration: 8f,
			working: true
		);
		Check(progress == 0.25f, "A held interaction should advance by elapsed time, not RPC count.");
		progress = ExtractionRules.RelayProgress(
			current: progress,
			delta: 20f,
			duration: 8f,
			working: false
		);
		Check(progress == 0.25f, "Releasing the task to move or fight must preserve the team's work.");
		progress = ExtractionRules.RelayProgress(
			current: progress,
			delta: 20f,
			duration: 8f,
			working: true
		);
		Check(progress == 1f, "The relay must clamp on completion rather than overflow.");
	}

	public static void Zone()
	{
		var atBoundary = ExtractionRules.InZone(
			horizontalDistance: 180f,
			heightDifference: 0f,
			radius: 180f
		);
		Check(atBoundary, "The visible boundary belongs to the boarding zone.");
		var outsideIsBoardable = ExtractionRules.InZone(
			horizontalDistance: 180.1f,
			heightDifference: 0f,
			radius: 180f
		);
		Check(!outsideIsBoardable, "Walking outside must revoke boarding before departure.");
		var roofIsBoardable = ExtractionRules.InZone(
			horizontalDistance: 0f,
			heightDifference: 100f,
			radius: 180f
		);
		Check(!roofIsBoardable, "A player on a roof above the pickup must not be aboard.");
		var invalidIsBoardable = ExtractionRules.InZone(
			horizontalDistance: float.NaN,
			heightDifference: 0f,
			radius: 180f
		);
		Check(!invalidIsBoardable, "Invalid positions cannot board.");
	}

	public static void Results()
	{
		var complete = Result(players: 2, followers: 1);
		Check(complete == ExtractionOutcome.Complete, "Everyone aboard is a complete evacuation.");
		var missingPlayer = Result(players: 1, followers: 1);
		Check(missingPlayer == ExtractionOutcome.Partial, "A player left behind must produce partial victory.");
		var missingFollower = Result(players: 2, followers: 0);
		Check(missingFollower == ExtractionOutcome.Partial, "Escaping without the rescued follower is not complete victory.");
		var wipedTeam = Result(players: 0, followers: 1);
		Check(wipedTeam == ExtractionOutcome.Failed, "A team wipe fails even if a follower reaches the pickup.");
		var missedPickup = Result(players: 0, followers: 0);
		Check(missedPickup == ExtractionOutcome.Failed, "Missing pickup must fail, not wait forever.");
	}

	private static ExtractionOutcome Result(int players, int followers)
	{
		return ExtractionRules.Result(
			extractedPlayers: players,
			totalPlayers: 2,
			extractedSurvivors: followers,
			totalSurvivors: 1
		);
	}

	public static void Swarm()
	{
		var initial = ExtractionRules.SpawnIntervalMultiplier(ExtractionPhase.Inbound, 0f);
		var middle = ExtractionRules.SpawnIntervalMultiplier(ExtractionPhase.Inbound, 0.5f);
		var final = ExtractionRules.SpawnIntervalMultiplier(ExtractionPhase.Inbound, 1f);
		Check(initial > middle && middle > final && final > 0f, "Inbound pressure must steadily ramp with a positive spawn interval.");
		var boarding = ExtractionRules.SpawnIntervalMultiplier(ExtractionPhase.Boarding, 0f);
		Check(boarding == final, "Boarding must sustain the peak swarm.");
		var preparation = ExtractionRules.SpawnIntervalMultiplier(ExtractionPhase.Relay, 1f);
		Check(preparation == 1f, "Preparation must preserve ordinary spawn tuning.");
	}

	public static void Schedule()
	{
		var extraction = GameModeRules.CreateSchedule(GameMode.Extraction);
		var events = extraction.Advance(elapsedSeconds: 301f, random: () => 0f);
		Check(events.Count == 0, "Extraction's authored rescue/pickup loop must not add random duplicate rescues or a match-ending boss.");
		var survival = GameModeRules.CreateSchedule(GameMode.Survival);
		events = survival.Advance(elapsedSeconds: 301f, random: () => 0f);
		var survivalHasBoss = events.Any(item => item.Kind == GameEventKind.Boss);
		Check(survivalHasBoss, "Survival's existing guaranteed boss must remain unchanged.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

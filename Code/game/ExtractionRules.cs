using System;

public enum GameMode
{
	Survival,
	Extraction
}

public enum ExtractionPhase
{
	Rescue,
	Relay,
	Ready,
	Inbound,
	Boarding,
	Departed
}

public enum ExtractionOutcome
{
	None,
	Failed,
	Partial,
	Complete
}

public enum ExtractionObjectiveState
{
	Upcoming,
	Current,
	Complete,
	Failed
}

public readonly record struct ExtractionPlayerSeat(
	ulong SteamId,
	string Name,
	bool Boarded = false,
	bool Extracted = false
);

public static class GameModeRules
{
	public static GameEventSchedule CreateSchedule(GameMode mode)
	{
		return mode == GameMode.Extraction
			? new GameEventSchedule(slots: [], fixedEvents: [])
			: new GameEventSchedule();
	}
}

/// <summary>Shared, engine-independent rules used by the authoritative extraction controller.</summary>
public static class ExtractionRules
{
	public static ExtractionObjectiveState ObjectiveState(
		ExtractionPhase objective,
		ExtractionPhase phase,
		ExtractionPhase departurePhase,
		ExtractionOutcome outcome
	)
	{
		if (objective < ExtractionPhase.Rescue || objective > ExtractionPhase.Boarding)
		{
			throw new ArgumentOutOfRangeException(nameof(objective));
		}

		if (phase == ExtractionPhase.Departed)
		{
			if (outcome is ExtractionOutcome.Complete or ExtractionOutcome.Partial)
			{
				return ExtractionObjectiveState.Complete;
			}

			phase = departurePhase;
			if (objective == phase)
			{
				return ExtractionObjectiveState.Failed;
			}
		}

		if (objective < phase)
		{
			return ExtractionObjectiveState.Complete;
		}

		return objective == phase ? ExtractionObjectiveState.Current : ExtractionObjectiveState.Upcoming;
	}

	public static float RelayProgress(
		float current,
		float delta,
		float duration,
		bool working
	)
	{
		if (!float.IsFinite(current) || !float.IsFinite(delta) || !float.IsFinite(duration)
			|| delta < 0f || duration <= 0f)
		{
			throw new ArgumentOutOfRangeException(nameof(duration));
		}

		if (working)
		{
			current += delta / duration;
		}

		return Math.Clamp(
			value: current,
			min: 0f,
			max: 1f
		);
	}

	public static bool InZone(
		float horizontalDistance,
		float heightDifference,
		float radius
	)
	{
		return float.IsFinite(horizontalDistance) && float.IsFinite(heightDifference)
			&& float.IsFinite(radius) && radius > 0f
			&& horizontalDistance >= 0f && horizontalDistance <= radius
			&& MathF.Abs(heightDifference) <= 80f;
	}

	public static ExtractionOutcome Result(
		int extractedPlayers,
		int totalPlayers,
		int extractedSurvivors,
		int totalSurvivors
	)
	{
		if (extractedPlayers < 0 || extractedPlayers > totalPlayers
			|| extractedSurvivors < 0 || extractedSurvivors > totalSurvivors
			|| totalPlayers < 0 || totalSurvivors < 0)
		{
			throw new ArgumentOutOfRangeException(nameof(extractedPlayers));
		}

		if (extractedPlayers == 0)
		{
			return ExtractionOutcome.Failed;
		}

		return extractedPlayers == totalPlayers && extractedSurvivors == totalSurvivors && totalSurvivors > 0
			? ExtractionOutcome.Complete
			: ExtractionOutcome.Partial;
	}

	public static float SpawnIntervalMultiplier(ExtractionPhase phase, float inboundProgress)
	{
		if (phase == ExtractionPhase.Inbound)
		{
			var progress = Math.Clamp(
				value: inboundProgress,
				min: 0f,
				max: 1f
			);
			return 0.35f + 0.65f * (1f - progress);
		}

		return phase == ExtractionPhase.Boarding ? 0.35f : 1f;
	}
}

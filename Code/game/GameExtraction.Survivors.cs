using Sandbox;
using System;

public readonly record struct ExtractionSurvivorSeat(
	Guid Id,
	bool Extracted = false
);

public sealed partial class GameExtraction
{
	[Sync(SyncFlags.FromHost)] public NetList<ExtractionSurvivorSeat> Survivors { get; private set; } = new();
	[Sync(SyncFlags.FromHost)] public int BoardedFollowers { get; private set; }

	private void UpdateSurvivors()
	{
		TrackSurvivors();
		var survivors = Scene.GetAllComponents<GameSurvivor>().Where(survivor => survivor.Active).ToList();
		if (!RescueEventStarted && survivors.Any(survivor => !survivor.IsDead))
		{
			RescueEventStarted = true;
		}

		var desiredPopulation = RequiredRescuedSurvivors + 1;
		if (Phase <= ExtractionPhase.Ready && survivors.Count(survivor => !survivor.IsDead) < desiredPopulation
			&& Manager.ElapsedSeconds >= _nextRescueAttempt)
		{
			_nextRescueAttempt = Manager.ElapsedSeconds + 2f;
			// This is the survivor owner's event/factory, not a second extraction-specific population.
			if (Manager.TryStartEvent(GameEventKind.RescueSurvivor))
			{
				RescueEventStarted = true;
				TrackSurvivors();
				survivors = Scene.GetAllComponents<GameSurvivor>().Where(survivor => survivor.Active).ToList();
				Manager.RecordRoundMoment("Extraction survivor located");
			}
		}

		RescuedFollowers = survivors.Count(IsFollowing);
		foreach (var survivor in survivors.Where(IsFollowing))
		{
			var leader = Scene.GetAllComponents<GamePlayer>().FirstOrDefault(player =>
				player.GameObject.Network.Owner?.SteamId == survivor.LeaderSteamId);
			if (!leader.IsValid() && survivor.IsPickupBoarded && Phase == ExtractionPhase.Boarding)
			{
				continue;
			}

			var shouldBoard = Phase == ExtractionPhase.Boarding && leader.IsValid() && IsBoarded(leader)
				&& (survivor.IsPickupBoarded || InBoardingZone(survivor.WorldPosition));
			if (shouldBoard != survivor.IsPickupBoarded)
			{
				survivor.SetPickupBoarded(extraction: this, expectedLeader: leader, boarded: shouldBoard);
			}
		}

		BoardedFollowers = Phase == ExtractionPhase.Boarding
			? survivors.Count(survivor => IsFollowing(survivor) && survivor.IsPickupBoarded)
			: 0;
	}

	private void TrackSurvivors()
	{
		foreach (var survivor in Scene.GetAllComponents<GameSurvivor>())
		{
			var id = survivor.GameObject.Id;
			if (!survivor.Active || Survivors.Any(existing => existing.Id == id))
			{
				continue;
			}

			var seat = new ExtractionSurvivorSeat(Id: id);
			Survivors.Add(seat);
			TotalSurvivors++;
		}
	}

	private static bool IsFollowing(GameSurvivor survivor)
	{
		return survivor.IsValid() && survivor.Active && !survivor.IsDead && survivor.IsRecruited;
	}

	private void ExtractBoardedSurvivors()
	{
		var survivors = Scene.GetAllComponents<GameSurvivor>().ToList();
		var players = Scene.GetAllComponents<GamePlayer>().Where(IsLiving).ToList();
		for (var i = 0; i < Survivors.Count; i++)
		{
			var seat = Survivors[i];
			var survivor = survivors.FirstOrDefault(candidate => candidate.GameObject.Id == seat.Id);
			if (seat.Extracted || !IsFollowing(survivor) || !survivor.IsPickupBoarded)
			{
				continue;
			}

			var leader = players.FirstOrDefault(player => player.GameObject.Network.Owner?.SteamId == survivor.LeaderSteamId);
			if (!leader.IsValid() || !survivor.TryExtract(expectedLeader: leader))
			{
				continue;
			}

			Survivors[i] = seat with { Extracted = true };
			ExtractedSurvivors++;
			Manager.RecordRoundMoment("Survivor extracted");
		}

		BoardedFollowers = 0;
	}
}

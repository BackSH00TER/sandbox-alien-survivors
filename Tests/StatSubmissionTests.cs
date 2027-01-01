using System;
using System.Text.Json;

internal static class StatSubmissionTests
{
	internal static void Rejoin()
	{
		var checkpoint = new GameStatSubmission().Advance(
			kills: 18d,
			bossKills: 1d,
			hasCompletion: true
		);
		var json = JsonSerializer.Serialize(checkpoint);
		var restored = JsonSerializer.Deserialize<GameStatSubmission>(json);
		var replay = restored.Advance(
			kills: 18d,
			bossKills: 1d,
			hasCompletion: true
		);
		Check(replay == checkpoint, "A rejoin, scene reload or host migration must not resubmit the same totals.");

		var stale = replay.Advance(
			kills: 6d,
			bossKills: 0d,
			hasCompletion: false
		);
		Check(stale == checkpoint, "An older replicated snapshot must not rewind the submission high-water marks.");
	}

	internal static void Deltas()
	{
		var previous = new GameStatSubmission { Kills = 10 };
		var next = previous.Advance(
			kills: 15d,
			bossKills: 1d,
			hasCompletion: true
		);
		Check(next.Kills - previous.Kills == 5d && next.BossKills - previous.BossKills == 1d,
			"Only newly host-credited kills should be submitted, including exactly one boss kill.");
		Check(next.HasCompletion && !previous.HasCompletion, "The completion must be independently submitted once.");
		var continued = next.Advance(
			kills: 20d,
			bossKills: 1d,
			hasCompletion: true
		);
		Check(continued.HasCompletion == next.HasCompletion && continued.BossKills == next.BossKills,
			"Later kill progress must not duplicate completion or boss credit.");
	}

	internal static void Invalid()
	{
		foreach (var invalid in new[] { -1d, double.NaN, double.PositiveInfinity, 1.5d, (double)int.MaxValue + 1d })
		{
			ExpectInvalid(kills: invalid, bossKills: 0d);
			ExpectInvalid(kills: 10d, bossKills: invalid);
		}

		try
		{
			new GameStatSubmission { Kills = -1 }.Advance(
				kills: 1d,
				bossKills: 0d,
				hasCompletion: false
			);
		}
		catch (ArgumentOutOfRangeException)
		{
			return;
		}

		throw new InvalidOperationException("A corrupt checkpoint must not produce an invalid platform delta.");
	}

	internal static void RevivalsAndLevels()
	{
		const string oldCheckpoint = "{\"Kills\":18,\"BossKills\":1,\"HasCompletion\":true}";
		var previous = JsonSerializer.Deserialize<GameStatSubmission>(oldCheckpoint);
		var next = previous.Advance(
			kills: 18d,
			bossKills: 1d,
			hasCompletion: true,
			timesRevived: 2d,
			level: 20d
		);
		Check(next.Kills == previous.Kills && next.BossKills == previous.BossKills
			&& next.HasCompletion == previous.HasCompletion,
			"Upgrading an existing checkpoint must not replay kills or completion.");
		Check(next.TimesRevived - previous.TimesRevived == 2d && next.Level == 20d,
			"New revival progress and the actual peak level must be independently checkpointed.");
		var json = JsonSerializer.Serialize(next);
		var restored = JsonSerializer.Deserialize<GameStatSubmission>(json);
		var stale = restored.Advance(
			kills: 18d,
			bossKills: 1d,
			hasCompletion: true,
			timesRevived: 1d,
			level: 10d
		);
		Check(stale == next, "Rejoining with stale revival/level snapshots must not resubmit either stat.");
		var continued = stale.Advance(
			kills: 18d,
			bossKills: 1d,
			hasCompletion: true,
			timesRevived: 3d,
			level: 20d
		);
		Check(continued.TimesRevived - stale.TimesRevived == 1d && continued.Level == stale.Level,
			"Another received revival must submit only its delta without repeating the peak level.");

		var anotherRound = new GameStatSubmission().Advance(
			kills: 0d,
			bossKills: 0d,
			hasCompletion: false,
			timesRevived: 0d,
			level: 10d
		);
		Check(anotherRound.Level == 10d && anotherRound.TimesRevived == 0d,
			"Levels from separate runs must never be added together.");
	}

	internal static void InvalidProgress()
	{
		foreach (var invalid in new[] { -1d, double.NaN, double.PositiveInfinity, 1.5d, (double)int.MaxValue + 1d })
		{
			ExpectInvalidProgress(timesRevived: invalid, level: 1d);
			ExpectInvalidProgress(timesRevived: 0d, level: invalid);
		}

		var largestCount = new GameStatSubmission().Advance(
			kills: int.MaxValue,
			bossKills: 0d,
			hasCompletion: false,
			timesRevived: int.MaxValue,
			level: int.MaxValue
		);
		Check(largestCount.Kills == int.MaxValue && largestCount.TimesRevived == int.MaxValue
			&& largestCount.Level == int.MaxValue, "The integer boundary must be preserved without overflow or rounding.");
	}

	internal static void BossVictories()
	{
		var host = new GameStatSubmission().Advance(
			kills: 12d,
			bossKills: 1d,
			hasCompletion: true,
			isGlobalBossReporter: true
		);
		var teammate = new GameStatSubmission().Advance(
			kills: 0d,
			bossKills: 1d,
			hasCompletion: true,
			isGlobalBossReporter: false
		);
		Check(host.BossKills == 1d && teammate.BossKills == 1d,
			"Every victory participant needs personal boss credit, even with no credited enemy kills.");
		var globalBossKills = (host.HasGlobalBossKill ? 1 : 0) + (teammate.HasGlobalBossKill ? 1 : 0);
		Check(globalBossKills == 1, "Two personal boss victories must contribute only one global session victory.");

		var noVictory = new GameStatSubmission().Advance(
			kills: 12d,
			bossKills: 0d,
			hasCompletion: false,
			isGlobalBossReporter: true
		);
		Check(!noVictory.HasGlobalBossKill, "Being the reporter must not submit a victory before the match boss is defeated.");
		var teammateJson = JsonSerializer.Serialize(teammate);
		var restored = JsonSerializer.Deserialize<GameStatSubmission>(teammateJson);
		var replay = restored.Advance(
			kills: 0d,
			bossKills: 1d,
			hasCompletion: true,
			isGlobalBossReporter: false
		);
		Check(replay == teammate, "A zero-kill teammate's victory must survive rejoin without duplicate personal credit.");
	}

	internal static void GlobalBossReplay()
	{
		const string oldCheckpoint = "{\"Kills\":18,\"BossKills\":1,\"HasCompletion\":true,\"TimesRevived\":2,\"Level\":20}";
		var previous = JsonSerializer.Deserialize<GameStatSubmission>(oldCheckpoint);
		var next = previous.Advance(
			kills: 18d,
			bossKills: 1d,
			hasCompletion: true,
			timesRevived: 2d,
			level: 20d,
			isGlobalBossReporter: true
		);
		Check(next.HasGlobalBossKill && !previous.HasGlobalBossKill,
			"A legacy checkpoint may submit the new session counter once for its designated reporter.");
		Check(next.Kills == previous.Kills && next.BossKills == previous.BossKills
			&& next.TimesRevived == previous.TimesRevived && next.Level == previous.Level,
			"Adding the global session counter must not replay personal stats.");
		var json = JsonSerializer.Serialize(next);
		var restored = JsonSerializer.Deserialize<GameStatSubmission>(json);
		var replay = restored.Advance(
			kills: 6d,
			bossKills: 0d,
			hasCompletion: false,
			timesRevived: 1d,
			level: 6d,
			isGlobalBossReporter: false
		);
		Check(replay == next, "Rejoin, stale snapshots and a host change must not replay a submitted global victory.");
	}

	private static void ExpectInvalidProgress(double timesRevived, double level)
	{
		try
		{
			new GameStatSubmission().Advance(
				kills: 0d,
				bossKills: 0d,
				hasCompletion: false,
				timesRevived: timesRevived,
				level: level
			);
		}
		catch (ArgumentOutOfRangeException)
		{
			return;
		}

		throw new InvalidOperationException("Invalid revival/level progress must be rejected before persistence.");
	}

	private static void ExpectInvalid(double kills, double bossKills)
	{
		try
		{
			new GameStatSubmission().Advance(
				kills: kills,
				bossKills: bossKills,
				hasCompletion: false
			);
		}
		catch (ArgumentOutOfRangeException)
		{
			return;
		}

		throw new InvalidOperationException("Invalid host totals must be rejected before persistence.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

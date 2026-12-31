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
		var previous = new GameStatSubmission { Kills = 10d };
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
		foreach (var invalid in new[] { -1d, double.NaN, double.PositiveInfinity })
		{
			ExpectInvalid(kills: invalid, bossKills: 0d);
			ExpectInvalid(kills: 10d, bossKills: invalid);
		}

		ExpectInvalid(kills: 0d, bossKills: 1d);
		try
		{
			new GameStatSubmission { Kills = double.NaN }.Advance(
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

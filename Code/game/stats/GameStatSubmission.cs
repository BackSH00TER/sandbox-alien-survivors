using System;

/// <summary>Local submission high-water marks for one host-authored round and player.</summary>
public sealed record GameStatSubmission
{
	public int Kills { get; init; }
	public int BossKills { get; init; }
	public bool HasCompletion { get; init; }
	public bool HasGlobalBossKill { get; init; }
	/// <summary>Greatest submitted revival count for this round.</summary>
	public int TimesRevived { get; init; }
	/// <summary>Greatest submitted actual player level for this round, or zero before a level is available.</summary>
	public int Level { get; init; }

	public GameStatSubmission Advance(
		double kills,
		double bossKills,
		bool hasCompletion,
		double timesRevived = 0d,
		double level = 0d,
		bool isGlobalBossReporter = false
	)
	{
		if (Kills < 0 || BossKills < 0 || TimesRevived < 0 || Level < 0)
		{
			throw new ArgumentOutOfRangeException(nameof(Kills), "Stored statistics must be nonnegative whole values.");
		}

		var killCount = ReadCount(value: kills, parameterName: nameof(kills));
		var bossCount = ReadCount(value: bossKills, parameterName: nameof(bossKills));
		var revivalCount = ReadCount(value: timesRevived, parameterName: nameof(timesRevived));
		var reachedLevel = ReadCount(value: level, parameterName: nameof(level));

		return new GameStatSubmission
		{
			Kills = Math.Max(Kills, killCount),
			BossKills = Math.Max(BossKills, bossCount),
			HasCompletion = HasCompletion || hasCompletion,
			HasGlobalBossKill = HasGlobalBossKill || (hasCompletion && isGlobalBossReporter),
			TimesRevived = Math.Max(TimesRevived, revivalCount),
			Level = Math.Max(Level, reachedLevel)
		};
	}

	private static int ReadCount(double value, string parameterName)
	{
		if (!double.IsFinite(value) || value < 0d || value > int.MaxValue || Math.Truncate(value) != value)
		{
			throw new ArgumentOutOfRangeException(parameterName, "Submitted statistics must be nonnegative whole values within the integer range.");
		}

		return (int)value;
	}
}

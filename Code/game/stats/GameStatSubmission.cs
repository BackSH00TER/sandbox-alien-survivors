using System;

/// <summary>Local submission high-water marks for one host-authored round and player.</summary>
public sealed record GameStatSubmission
{
	public double Kills { get; init; }
	public double BossKills { get; init; }
	public bool HasCompletion { get; init; }
	public bool HasGlobalBossKill { get; init; }
	/// <summary>Greatest submitted revival count for this round.</summary>
	public double TimesRevived { get; init; }
	/// <summary>Greatest submitted actual player level for this round, or zero before a level is available.</summary>
	public double Level { get; init; }

	public GameStatSubmission Advance(
		double kills,
		double bossKills,
		bool hasCompletion,
		double timesRevived = 0d,
		double level = 0d,
		bool isGlobalBossReporter = false
	)
	{
		if (!double.IsFinite(Kills) || !double.IsFinite(BossKills) || Kills < 0d || BossKills < 0d
			|| !double.IsFinite(kills) || !double.IsFinite(bossKills) || kills < 0d || bossKills < 0d)
		{
			throw new ArgumentOutOfRangeException(nameof(kills), "Submitted kill and boss-victory totals must be finite and nonnegative.");
		}

		if (!double.IsFinite(TimesRevived) || TimesRevived < 0d
			|| !double.IsFinite(timesRevived) || timesRevived < 0d)
		{
			throw new ArgumentOutOfRangeException(nameof(timesRevived), "Submitted revival totals must be finite and nonnegative.");
		}

		if (!double.IsFinite(Level) || Level < 0d || System.Math.Truncate(Level) != Level
			|| !double.IsFinite(level) || level < 0d || System.Math.Truncate(level) != level)
		{
			throw new ArgumentOutOfRangeException(nameof(level), "Submitted levels must be finite, nonnegative whole values.");
		}

		return new GameStatSubmission
		{
			Kills = Math.Max(Kills, kills),
			BossKills = Math.Max(BossKills, bossKills),
			HasCompletion = HasCompletion || hasCompletion,
			HasGlobalBossKill = HasGlobalBossKill || (hasCompletion && isGlobalBossReporter),
			TimesRevived = Math.Max(TimesRevived, timesRevived),
			Level = Math.Max(Level, level)
		};
	}
}

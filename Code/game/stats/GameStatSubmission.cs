using System;

/// <summary>Local submission high-water marks for one host-authored round and player.</summary>
public sealed record GameStatSubmission
{
	public double Kills { get; init; }
	public double BossKills { get; init; }
	public bool HasCompletion { get; init; }

	public GameStatSubmission Advance(
		double kills,
		double bossKills,
		bool hasCompletion
	)
	{
		if (!double.IsFinite(Kills) || !double.IsFinite(BossKills) || Kills < 0d || BossKills < 0d || BossKills > Kills
			|| !double.IsFinite(kills) || !double.IsFinite(bossKills) || kills < 0d || bossKills < 0d || bossKills > kills)
		{
			throw new ArgumentOutOfRangeException(nameof(kills), "Submitted kill totals must be finite, nonnegative and consistent.");
		}

		return new GameStatSubmission
		{
			Kills = Math.Max(Kills, kills),
			BossKills = Math.Max(BossKills, bossKills),
			HasCompletion = HasCompletion || hasCompletion
		};
	}
}

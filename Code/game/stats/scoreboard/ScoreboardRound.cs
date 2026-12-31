using System.Collections.Generic;
using System.Linq;

/// <summary>One player's results, in the form every scoreboard layout reads.</summary>
public sealed class ScoreboardPlayer
{
	public string Name { get; init; }
	public bool IsLocal { get; init; }
	public string Color { get; set; }
	public IReadOnlyDictionary<string, float> Totals { get; init; } = new Dictionary<string, float>();
	public IReadOnlyList<GameStatBucket> Buckets { get; init; } = new List<GameStatBucket>();
	public IReadOnlyList<GameStatMoment> Moments { get; init; } = new List<GameStatMoment>();
	public IReadOnlyList<GameStatPoint> Levels { get; init; } = new List<GameStatPoint>();

	public float Get(string key)
	{
		return Totals.TryGetValue(key, out var value) ? value : 0f;
	}
}

/// <summary>A finished round. Players are ranked by damage dealt, best first.</summary>
public sealed class ScoreboardRound
{
	private const string LocalColor = "#4de38a";
	private static readonly string[] TeammateColors = { "#5db7ff", "#ff9a5c", "#c58bff", "#ff7c91", "#5fe0d8", "#e6e07a" };

	public IReadOnlyList<ScoreboardPlayer> Players { get; }
	public IReadOnlyList<GameStatMoment> Moments { get; }
	public float Duration { get; }
	public bool IsWon { get; }

	/// <summary>What each player was best at.</summary>
	public IReadOnlyDictionary<ScoreboardPlayer, ScoreboardAward> Awards { get; }

	/// <summary>Changes whenever the results change, so layouts can tell when to redraw.</summary>
	public int Version { get; }

	public ScoreboardRound(
		IEnumerable<ScoreboardPlayer> players,
		IReadOnlyList<GameStatMoment> moments,
		float duration,
		bool isWon,
		int version
	)
	{
		Players = players
			.OrderByDescending(player => player.Get(GameStatKeys.DamageDealt))
			.ThenByDescending(player => player.Get(GameStatKeys.Kills))
			.ToList();
		Moments = moments;
		Duration = duration;
		IsWon = isWon;
		Version = version;

		var teammateIndex = 0;
		foreach (var player in Players)
		{
			player.Color = player.IsLocal ? LocalColor : TeammateColors[teammateIndex++ % TeammateColors.Length];
		}

		Awards = ScoreboardAwards.Assign(this);
	}

	/// <summary>The best value any player reached, or 0 when nobody has the stat.</summary>
	public float Best(string key)
	{
		return Players.Count > 0 ? Players.Max(player => player.Get(key)) : 0f;
	}

	public static string FormatTime(float seconds)
	{
		var wholeSeconds = (int)seconds;
		return $"{wholeSeconds / 60}:{wholeSeconds % 60:00}";
	}
}

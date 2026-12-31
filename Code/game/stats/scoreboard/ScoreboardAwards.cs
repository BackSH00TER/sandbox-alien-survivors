using System.Collections.Generic;
using System.Linq;

public readonly record struct ScoreboardAward(
	string Title,
	string Icon,
	string Reason
);

/// <summary>Gives every player one thing they were best at, without repeating an award.</summary>
public static class ScoreboardAwards
{
	private readonly record struct Rule(
		string Key,
		string Title,
		string Icon,
		string Unit
	);

	// Most impressive first, because each player keeps the first award they win.
	private static readonly Rule[] Rules =
	{
		new(
			Key: GameStatKeys.DamageDealtToBoss,
			Title: "Boss slayer",
			Icon: "star",
			Unit: "boss damage"
		),
		new(
			Key: GameStatKeys.Kills,
			Title: "Exterminator",
			Icon: "pest_control",
			Unit: "kills"
		),
		new(
			Key: GameStatKeys.DamageDealt,
			Title: "Heavy hitter",
			Icon: "swords",
			Unit: "damage"
		),
		new(
			Key: GameStatKeys.DamageTaken,
			Title: "Damage sponge",
			Icon: "shield",
			Unit: "damage taken"
		),
		new(
			Key: GameStatKeys.ArmorGained,
			Title: "Well armored",
			Icon: "security",
			Unit: "armor gained"
		)
	};

	public static IReadOnlyDictionary<ScoreboardPlayer, ScoreboardAward> Assign(ScoreboardRound round)
	{
		var awards = new Dictionary<ScoreboardPlayer, ScoreboardAward>();
		foreach (var rule in Rules)
		{
			var winner = round.Players
				.Where(player => player.Get(rule.Key) > 0f)
				.OrderByDescending(player => player.Get(rule.Key))
				.FirstOrDefault();
			if (winner == null || awards.ContainsKey(winner))
			{
				continue;
			}

			var amount = ScoreboardNumber.Format(winner.Get(rule.Key));
			awards[winner] = new ScoreboardAward(
				Title: rule.Title,
				Icon: rule.Icon,
				Reason: $"{amount} {rule.Unit}"
			);
		}

		foreach (var player in round.Players.Where(player => !awards.ContainsKey(player)))
		{
			var hasDied = player.Get(GameStatKeys.Deaths) > 0f;
			awards[player] = new ScoreboardAward(
				Title: hasDied ? "Team player" : "Survivor",
				Icon: hasDied ? "groups" : "favorite",
				Reason: hasDied ? "Fought to the end" : "Never went down"
			);
		}

		return awards;
	}
}

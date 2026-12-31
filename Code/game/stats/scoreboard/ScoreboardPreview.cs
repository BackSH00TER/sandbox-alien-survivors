using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;

public enum ScoreboardStyle
{
	Classic = 0,
	Standings = 1,
	Podium = 2,
	Cards = 3,
	Compare = 4,
	Recap = 5
}

/// <summary>Picks the end of round layout, and can show one with made-up results without playing a round.</summary>
public static class ScoreboardPreview
{
	private const float Duration = 732f;

	[ConVar("scoreboard_style", Help = "End of round layout: 0 classic, 1 standings, 2 podium, 3 cards, 4 compare, 5 recap.")]
	public static int StyleIndex { get; set; } = (int)ScoreboardStyle.Recap;

	[ConVar("scoreboard_preview", Help = "Shows the end of round screen with made-up results.")]
	public static bool IsActive { get; set; }

	public static ScoreboardStyle Style
	{
		get
		{
			var style = (ScoreboardStyle)StyleIndex;
			return Enum.IsDefined(style) ? style : ScoreboardStyle.Recap;
		}
	}

	[SkipHotload] private static ScoreboardRound _round;

	public static ScoreboardRound Round => _round ??= CreateRound();

	private static ScoreboardRound CreateRound()
	{
		var players = new List<ScoreboardPlayer>
		{
			CreatePlayer(
				name: "Nova",
				isLocal: false,
				seed: 3,
				strength: 1.18f,
				deathSeconds: new[] { 498f }
			),
			CreatePlayer(
				name: "You",
				isLocal: true,
				seed: 11,
				strength: 1f,
				deathSeconds: Array.Empty<float>()
			),
			CreatePlayer(
				name: "Rusty",
				isLocal: false,
				seed: 23,
				strength: 0.78f,
				deathSeconds: new[] { 266f, 560f }
			),
			CreatePlayer(
				name: "Pickles",
				isLocal: false,
				seed: 42,
				strength: 0.55f,
				deathSeconds: new[] { 185f, 402f, 640f }
			)
		};
		var moments = new List<GameStatMoment>
		{
			new(0f, "world", "Round started"),
			new(150f, "world", "Weapon airdrop arrived"),
			new(290f, "world", "Thick fog rolled in"),
			new(430f, "world", "Alien dropship arrived"),
			new(600f, "world", "Boss spawned"),
			new(Duration, "world", GameManager.BossDefeatedMoment)
		};
		return new ScoreboardRound(
			players: players,
			moments: moments,
			duration: Duration,
			isWon: true,
			version: 1
		);
	}

	private static ScoreboardPlayer CreatePlayer(
		string name,
		bool isLocal,
		int seed,
		float strength,
		IReadOnlyList<float> deathSeconds
	)
	{
		var random = new Random(seed);
		var history = new GameStatHistory();
		var totals = new Dictionary<string, float>();
		var moments = new List<GameStatMoment>();
		var levels = new List<GameStatPoint>();

		void Add(string key, float amount, float seconds)
		{
			history.Add(
				key: key,
				amount: amount,
				seconds: seconds
			);
			totals[key] = totals.GetValueOrDefault(key) + amount;
		}

		for (var seconds = 7f; seconds < Duration; seconds += GameStatHistory.BucketSeconds)
		{
			var growth = strength * (0.3f + seconds / Duration) * (0.6f + random.NextSingle() * 0.8f);
			var isBossFight = seconds > 600f;
			var kind = isBossFight ? GameEnemyKind.Boss : (GameEnemyKind)random.Next(3);
			var type = random.Next(3) == 0 ? GameDamageType.Fire : GameDamageType.Physical;
			var damage = MathF.Round(growth * 900f);
			Add(GameStatKeys.DamageDealt, damage, seconds);
			Add(GameStatKeys.DamageDealtByType(type), damage, seconds);
			Add(GameStatKeys.DamageDealtToEnemy(kind), damage, seconds);
			if (isBossFight)
			{
				Add(GameStatKeys.DamageDealtToBoss, damage, seconds);
			}

			var kills = 1f + MathF.Floor(growth * 9f);
			var killKind = (GameEnemyKind)random.Next(3);
			Add(GameStatKeys.Kills, kills, seconds);
			Add(GameStatKeys.KillsByEnemy(killKind), kills, seconds);

			var taken = 4f + MathF.Round(random.NextSingle() * 40f / strength);
			Add(GameStatKeys.DamageTaken, taken, seconds);
			Add(GameStatKeys.DamageTakenByType(GameDamageType.Physical), taken, seconds);
		}

		Add(GameStatKeys.ArmorGained, 25f * random.Next(2, 9), 300f);
		foreach (var seconds in deathSeconds)
		{
			Add(GameStatKeys.Deaths, 1f, seconds);
			Add(GameStatKeys.TimesRevived, 1f, seconds + 24f);
			moments.Add(new GameStatMoment(
				Seconds: seconds,
				Kind: "survival",
				Label: "Deaths",
				Icon: "/ui/icons/skull.svg"
			));
			moments.Add(new GameStatMoment(
				Seconds: seconds + 24f,
				Kind: "survival",
				Label: "Times revived"
			));
		}

		// Levels come quickly at first, which is what used to pile upgrade icons on top of each other.
		var picks = ModifierCatalog.All.OrderBy(_ => random.Next()).Take(6).ToList();
		var levelCount = (int)(18f * MathF.Sqrt(strength));
		for (var level = 2; level <= levelCount; level++)
		{
			var progress = (level - 1f) / levelCount;
			var seconds = MathF.Pow(progress, 1.5f) * Duration * 0.95f + random.NextSingle() * 6f;
			var definition = picks[(int)(MathF.Pow(random.NextSingle(), 1.6f) * picks.Count)];
			var key = GameStatKeys.ModifierPicked(definition.Id);
			Add(key, 1f, seconds);
			levels.Add(new GameStatPoint(seconds, level));
			moments.Add(new GameStatMoment(
				Seconds: seconds,
				Kind: "modifier",
				Label: definition.Name,
				Icon: definition.Icon
			));
		}

		return new ScoreboardPlayer
		{
			Name = name,
			IsLocal = isLocal,
			Totals = totals,
			Buckets = history.Snapshot(),
			Moments = moments,
			Levels = levels.OrderBy(point => point.Seconds).ToList()
		};
	}
}

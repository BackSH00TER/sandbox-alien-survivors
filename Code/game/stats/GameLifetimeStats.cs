using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Sandbox;
using Sandbox.Services;

/// <summary>Submits only the local player's replicated, host-authored round progress to s&amp;box.</summary>
public static class GameLifetimeStats
{
	public const string CompletionSeconds = "boss_completion_seconds";
	public const string GlobalBossKills = "boss_sessions_completed";
	public static string BossKills => GameStatKeys.KillsByEnemy(GameEnemyKind.Boss);
	public static string SubmissionError { get; private set; }

	public static bool IsAvailable => !Game.IsEditor
		&& !string.IsNullOrWhiteSpace(Game.Ident)
		&& Game.Ident.Contains('.')
		&& !Game.Ident.StartsWith("local.", StringComparison.OrdinalIgnoreCase);

	public static void Submit(GamePlayerStats player, GameRoundState round)
	{
		if (!IsAvailable || !round.IsValid() || round.RoundId == Guid.Empty
			|| player.OwnerSteamId == 0 || player.OwnerSteamId != (ulong)Game.SteamId)
		{
			return;
		}

		try
		{
			SubmitProgress(player, round);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
			or JsonException or InvalidOperationException or ArgumentOutOfRangeException)
		{
			SubmissionError = "Some personal statistics could not be submitted. See the game console.";
			Log.Error($"Could not submit personal statistics: {exception.Message}");
		}
	}

	private static void SubmitProgress(GamePlayerStats player, GameRoundState round)
	{
		var path = $"stats-checkpoint-{player.OwnerSteamId}-{round.RoundId:N}.json";
		var previous = FileSystem.Data.FileExists(path)
			? FileSystem.Data.ReadJson<GameStatSubmission>(path)
			: new GameStatSubmission();
		if (previous == null)
		{
			throw new JsonException("The local stats checkpoint is invalid; refusing to resubmit round totals.");
		}

		var pawn = player.GetComponent<GamePlayer>();
		double level = player.HistoryLevels.Count > 0 ? player.HistoryLevels[^1].Value : 0d;
		if (pawn.IsValid())
		{
			level = Math.Max(level, pawn.Level);
		}

		var hasCompletion = round.State == GameState.Ended && round.BossDefeated
			&& round.CompletionPlayers.Contains(player.OwnerSteamId);
		var next = previous.Advance(
			kills: player.Get(GameStatKeys.Kills),
			bossKills: hasCompletion ? 1d : 0d,
			hasCompletion: hasCompletion,
			timesRevived: player.Get(GameStatKeys.TimesRevived),
			level: level,
			isGlobalBossReporter: player.OwnerSteamId == round.GlobalBossKillReporterSteamId
		);
		if (next == previous)
		{
			return;
		}

		// The platform has no idempotency key. Prefer a missed batch to replaying it after a crash/rejoin.
		FileSystem.Data.WriteJson(path, next);
		if (next.Kills > previous.Kills)
		{
			Stats.Increment(name: GameStatKeys.Kills, amount: next.Kills - previous.Kills);
		}

		if (next.BossKills > previous.BossKills)
		{
			Stats.Increment(name: BossKills, amount: next.BossKills - previous.BossKills);
		}

		if (next.HasGlobalBossKill && !previous.HasGlobalBossKill)
		{
			Stats.Increment(name: GlobalBossKills, amount: 1d);
		}

		if (next.TimesRevived > previous.TimesRevived)
		{
			Stats.Increment(name: GameStatKeys.TimesRevived, amount: next.TimesRevived - previous.TimesRevived);
		}

		if (next.Level > previous.Level)
		{
			Stats.SetValue(
				name: GameStatKeys.Level,
				amount: next.Level,
				data: null
			);
		}

		if (next.HasCompletion && !previous.HasCompletion)
		{
			var data = new Dictionary<string, object>
			{
				["players"] = round.CompletionPlayers.Count
			};
			Stats.SetValue(
				name: CompletionSeconds,
				amount: round.RoundEndedAt,
				data: data
			);
		}

		Stats.Flush();
	}
}

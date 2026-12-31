using System;
using System.Linq;

internal static class AchievementTests
{
	internal static void SharedBossCredit()
	{
		var participants = new ulong[] { 10, 20 };
		foreach (var participant in participants)
		{
			var awards = GameAchievementRules.ManualAwards(
				steamId: participant,
				bossDefeated: true,
				bossParticipants: participants,
				survived: false,
				rescuers: Array.Empty<ulong>()
			);
			Check(awards.SequenceEqual(new[] { "boss_slayer" }), "Every victory participant qualifies even without survival or killing-blow evidence.");
		}

		var lateJoiner = GameAchievementRules.ManualAwards(
			steamId: 30,
			bossDefeated: true,
			bossParticipants: participants,
			survived: false,
			rescuers: Array.Empty<ulong>()
		);
		Check(!lateJoiner.Any(), "Joining an ended session cannot retroactively qualify for its boss kill.");
		var loss = GameAchievementRules.ManualAwards(
			steamId: 10,
			bossDefeated: false,
			bossParticipants: participants,
			survived: false,
			rescuers: Array.Empty<ulong>()
		);
		Check(!loss.Any(), "A round ending without a boss defeat must not grant boss credit.");
	}

	internal static void TeammateCredit()
	{
		Check(!GameAchievementRules.IsTeammateRevive(rescuerSteamId: 10, revivedSteamId: 10), "Self-revival must not qualify.");
		Check(!GameAchievementRules.IsTeammateRevive(rescuerSteamId: 0, revivedSteamId: 20), "An unattributed flare cannot qualify.");
		Check(!GameAchievementRules.IsTeammateRevive(rescuerSteamId: 10, revivedSteamId: 0), "An unknown recipient cannot qualify.");
		Check(GameAchievementRules.IsTeammateRevive(rescuerSteamId: 10, revivedSteamId: 20), "Successful distinct-account revival qualifies.");
		var rescuerAwards = GameAchievementRules.ManualAwards(
			steamId: 10,
			bossDefeated: false,
			bossParticipants: Array.Empty<ulong>(),
			survived: false,
			rescuers: new ulong[] { 10 }
		);
		var recipientAwards = GameAchievementRules.ManualAwards(
			steamId: 20,
			bossDefeated: false,
			bossParticipants: Array.Empty<ulong>(),
			survived: false,
			rescuers: new ulong[] { 10 }
		);
		Check(rescuerAwards.SequenceEqual(new[] { "revive_teammate" }) && !recipientAwards.Any(), "Manual rescuer credit is distinct from the recipient's stat achievement.");
	}

	internal static void SurvivalBoundary()
	{
		var connection = Guid.NewGuid();
		var life = new GameAchievementLife().Advance(
			seconds: 20f,
			deaths: 0f,
			alive: true,
			connectionId: connection
		);
		life = life.Advance(
			seconds: 319.99f,
			deaths: 0f,
			alive: true,
			connectionId: connection
		);
		Check(!life.Qualified, "Five minutes must be measured from this player's observed life, not round start.");
		life = life.Advance(
			seconds: 320f,
			deaths: 0f,
			alive: true,
			connectionId: connection
		);
		Check(life.Qualified, "Exactly 300 continuous seconds qualifies.");
		life = life.Advance(
			seconds: 321f,
			deaths: 1f,
			alive: false,
			connectionId: connection
		);
		Check(life.Qualified, "A later death must not erase an already earned achievement.");
	}

	internal static void DeathAndReconnect()
	{
		var connection = Guid.NewGuid();
		var life = new GameAchievementLife().Advance(
			seconds: 0f,
			deaths: 0f,
			alive: true,
			connectionId: connection
		);
		life = life.Advance(
			seconds: 299f,
			deaths: 1f,
			alive: true,
			connectionId: connection
		);
		life = life.Advance(
			seconds: 300f,
			deaths: 1f,
			alive: true,
			connectionId: connection
		);
		Check(!life.Qualified, "A death and revival between samples must restart the life.");
		life = life.Advance(
			seconds: 599f,
			deaths: 1f,
			alive: true,
			connectionId: Guid.NewGuid()
		);
		Check(!life.Qualified && life.StartedAt == 599f, "Rejoining cannot count disconnected time.");
	}

	internal static void DeadTime()
	{
		var connection = Guid.NewGuid();
		var life = new GameAchievementLife().Advance(
			seconds: 0f,
			deaths: 1f,
			alive: false,
			connectionId: connection
		);
		life = life.Advance(
			seconds: 600f,
			deaths: 1f,
			alive: true,
			connectionId: connection
		);
		Check(!life.Qualified && life.StartedAt == 600f, "Dead time cannot qualify a revived player.");
		life = life.Advance(
			seconds: 900f,
			deaths: 1f,
			alive: true,
			connectionId: connection
		);
		Check(life.Qualified, "A complete life after revival qualifies.");
	}

	internal static void StableEvidence()
	{
		var connection = Guid.NewGuid();
		var life = new GameAchievementLife().Advance(
			seconds: 10f,
			deaths: 0f,
			alive: true,
			connectionId: connection
		);
		var unchanged = life.Advance(
			seconds: 11f,
			deaths: 0f,
			alive: true,
			connectionId: connection
		);
		Check(unchanged == life, "An ongoing unqualified life must not require per-frame replicated updates.");
		var resumed = unchanged.Advance(
			seconds: 310f,
			deaths: 0f,
			alive: true,
			connectionId: connection
		);
		Check(resumed.Qualified, "A host resuming the same replicated life retains its start time.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

using System;
using System.Collections.Generic;
using System.Linq;

public static class GameAchievementRules
{
	public static IEnumerable<string> ManualAwards(
		ulong steamId,
		bool bossDefeated,
		IEnumerable<ulong> bossParticipants,
		bool survived,
		IEnumerable<ulong> rescuers
	)
	{
		if (steamId == 0)
		{
			throw new ArgumentOutOfRangeException(nameof(steamId));
		}

		ArgumentNullException.ThrowIfNull(bossParticipants);
		ArgumentNullException.ThrowIfNull(rescuers);
		if (bossDefeated && bossParticipants.Contains(steamId))
		{
			yield return "boss_slayer";
		}

		if (survived)
		{
			yield return "hold_the_line";
		}

		if (rescuers.Contains(steamId))
		{
			yield return "revive_teammate";
		}
	}

	public static bool IsTeammateRevive(ulong rescuerSteamId, ulong revivedSteamId)
	{
		return rescuerSteamId != 0 && revivedSteamId != 0 && rescuerSteamId != revivedSteamId;
	}
}

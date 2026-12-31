using System;

internal static class SoundTests
{
	public static void Throttle()
	{
		var throttle = new SoundThrottle(minimumInterval: 0.05f);
		Check(throttle.TryPlay(sound: "hit", now: 1f), "The first play must be heard.");
		Check(!throttle.TryPlay(sound: "hit", now: 1.02f), "An immediate repeat must be dropped.");
		Check(throttle.TryPlay(sound: "death", now: 1.02f), "Different sounds must not limit each other.");
		Check(throttle.TryPlay(sound: "hit", now: 1.06f), "Dropped repeats must not extend the limit.");
		Check(throttle.TryPlay(sound: "hit", now: 0f), "A restarted clock must not mute sounds.");
	}

	public static void ThrottleSources()
	{
		var throttle = new SoundThrottle(minimumInterval: 0.025f);
		var firstPlayer = Guid.NewGuid();
		var secondPlayer = Guid.NewGuid();
		var firstShot = throttle.TryPlay(
			sound: "rifle",
			now: 1f,
			source: firstPlayer
		);
		var otherPlayerShot = throttle.TryPlay(
			sound: "rifle",
			now: 1f,
			source: secondPlayer
		);
		var earlyNextShot = throttle.TryPlay(
			sound: "rifle",
			now: 1.04f,
			source: firstPlayer
		);
		var duplicateShot = throttle.TryPlay(
			sound: "rifle",
			now: 1.05f,
			source: firstPlayer
		);
		Check(firstShot, "The first shot must be heard.");
		Check(otherPlayerShot, "Players firing the same weapon must not silence each other.");
		Check(earlyNextShot, "A maximum fire rate shot arriving slightly early must be heard.");
		Check(!duplicateShot, "An immediate repeat from one player must be dropped.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

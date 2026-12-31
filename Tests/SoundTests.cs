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

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

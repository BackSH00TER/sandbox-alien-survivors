using System.Collections.Generic;

/// <summary>Drops a sound that repeats too soon after its last play. Each sound is limited separately.</summary>
public sealed class SoundThrottle
{
	private readonly float _minimumInterval;
	private readonly Dictionary<string, float> _lastPlayed = new();

	public SoundThrottle(float minimumInterval)
	{
		_minimumInterval = minimumInterval;
	}

	public bool TryPlay(string sound, float now)
	{
		if (_lastPlayed.TryGetValue(sound, out var lastPlayed))
		{
			var elapsed = now - lastPlayed;
			// A clock that went backwards has restarted, so it must not mute the sound.
			if (elapsed >= 0f && elapsed < _minimumInterval)
			{
				return false;
			}
		}

		_lastPlayed[sound] = now;
		return true;
	}
}

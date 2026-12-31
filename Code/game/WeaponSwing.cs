using System;

/// <summary>Visual swing of a melee weapon: a short windup to the right, a fast sweep left, then an eased return.</summary>
internal struct WeaponSwing
{
	internal const float MaximumDuration = 0.45f;
	internal const float SweepDegrees = 75f;
	internal const float WindupEnd = 0.15f;
	internal const float SweepEnd = 0.5f;

	private float _startTime;
	private float _startAngle;
	private float _duration;

	/// <summary>Starts from the current angle and fits the attack interval, so fast swings never pop.</summary>
	public void Start(float time, float attackInterval)
	{
		_startAngle = Angle(time);
		_startTime = time;
		_duration = MathF.Min(MaximumDuration, attackInterval);
	}

	/// <summary>Current yaw away from the aim, in degrees. Positive is to the player's left.</summary>
	public readonly float Angle(float time)
	{
		if (_duration <= 0f)
		{
			return 0f;
		}

		var progress = MathF.Max(0f, time - _startTime) / _duration;
		if (progress >= 1f)
		{
			return 0f;
		}

		if (progress < WindupEnd)
		{
			return Ease(
				from: _startAngle,
				to: -SweepDegrees,
				fraction: progress / WindupEnd
			);
		}

		if (progress < SweepEnd)
		{
			return Ease(
				from: -SweepDegrees,
				to: SweepDegrees,
				fraction: (progress - WindupEnd) / (SweepEnd - WindupEnd)
			);
		}

		return Ease(
			from: SweepDegrees,
			to: 0f,
			fraction: (progress - SweepEnd) / (1f - SweepEnd)
		);
	}

	private static float Ease(
		float from,
		float to,
		float fraction
	)
	{
		var eased = fraction * fraction * (3f - 2f * fraction);
		return from + (to - from) * eased;
	}
}

using System;

internal sealed class EnemyAggro<T> where T : class
{
	private readonly float _switchCooldown;
	private readonly float _duration;
	private readonly Func<T, bool> _isEligible;
	private T _pendingTarget;
	private float _nextSwitchTime;
	private float _expiryTime;

	public T Target { get; private set; }

	/// <param name="switchCooldown">Minimum seconds before a competing shooter can take aggro.</param>
	/// <param name="duration">Seconds aggro lasts after the target's latest hit.</param>
	/// <param name="isEligible">Whether a player can currently hold aggro.</param>
	public EnemyAggro(
		float switchCooldown,
		float duration,
		Func<T, bool> isEligible
	)
	{
		_switchCooldown = switchCooldown;
		_duration = duration;
		_isEligible = isEligible;
	}

	public void Advance(float now)
	{
		if (Target != null && !_isEligible(Target))
		{
			Target = null;
		}

		if (_pendingTarget != null && !_isEligible(_pendingTarget))
		{
			_pendingTarget = null;
		}

		if (_pendingTarget != null && (Target == null || now >= _nextSwitchTime))
		{
			SwitchTarget(_pendingTarget, now);
		}

		if (Target != null && now >= _expiryTime)
		{
			Target = null;
		}
	}

	public void RecordHit(T shooter, float now)
	{
		Advance(now);
		if (ReferenceEquals(Target, shooter))
		{
			_expiryTime = now + _duration;
			return;
		}

		if (Target == null || now >= _nextSwitchTime)
		{
			SwitchTarget(shooter, now);
			return;
		}

		_pendingTarget = shooter;
	}

	private void SwitchTarget(T target, float now)
	{
		Target = target;
		_pendingTarget = null;
		_nextSwitchTime = now + _switchCooldown;
		_expiryTime = now + _duration;
	}
}

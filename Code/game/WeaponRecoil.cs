using System;

/// <summary>Visual kick played on each shot: a fast snap back, then an eased return to the aiming pose.</summary>
internal struct WeaponRecoil
{
	internal const float SnapDuration = 0.03f;
	internal const float RecoverDuration = 0.22f;

	private float _startTime;
	private float _startAmount;
	private bool _hasFired;

	/// <summary>Starts from the current kick, so rapid fire never pops back to the rest pose.</summary>
	public void Fire(float time)
	{
		_startAmount = Amount(time);
		_startTime = time;
		_hasFired = true;
	}

	/// <summary>Current kick, from 0 at rest to 1 at its peak.</summary>
	public readonly float Amount(float time)
	{
		if (!_hasFired)
		{
			return 0f;
		}

		var elapsed = MathF.Max(0f, time - _startTime);
		if (elapsed < SnapDuration)
		{
			return _startAmount + (1f - _startAmount) * elapsed / SnapDuration;
		}

		var remaining = MathF.Max(0f, 1f - (elapsed - SnapDuration) / RecoverDuration);
		return remaining * remaining;
	}
}

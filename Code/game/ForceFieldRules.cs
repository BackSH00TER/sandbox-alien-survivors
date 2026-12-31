using System;

public readonly record struct ForceFieldState(int Hits, float RechargeRemaining)
{
	public static ForceFieldState Charged(int capacity)
	{
		Validate(capacity: capacity, rechargeSeconds: 1f);
		return new ForceFieldState(capacity, 0f);
	}

	public ForceFieldState Advance(
		float elapsed,
		int capacity,
		float rechargeSeconds
	)
	{
		Validate(capacity: capacity, rechargeSeconds: rechargeSeconds);
		if (!float.IsFinite(elapsed) || elapsed < 0f)
		{
			throw new ArgumentOutOfRangeException(nameof(elapsed));
		}

		if (Hits > 0)
		{
			return this;
		}

		var remaining = MathF.Max(0f, RechargeRemaining - elapsed);
		return remaining > 0f ? new ForceFieldState(0, remaining) : Charged(capacity);
	}

	public bool TryAbsorb(float rechargeSeconds, out ForceFieldState next)
	{
		Validate(capacity: 1, rechargeSeconds: rechargeSeconds);
		next = this;
		if (Hits <= 0)
		{
			return false;
		}

		var hits = Hits - 1;
		next = new ForceFieldState(hits, hits == 0 ? rechargeSeconds : 0f);
		return true;
	}

	private static void Validate(int capacity, float rechargeSeconds)
	{
		if (capacity <= 0 || !float.IsFinite(rechargeSeconds) || rechargeSeconds <= 0f)
		{
			throw new ArgumentOutOfRangeException(nameof(capacity), "Force fields require positive capacity and finite positive recharge time.");
		}
	}
}

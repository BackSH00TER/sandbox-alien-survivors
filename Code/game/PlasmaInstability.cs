using System;
using System.Collections.Generic;

/// <summary>One target's independently expiring charges; the triggering hit supplies rupture damage and credit.</summary>
public sealed class PlasmaInstability
{
	public const int ChargesToRupture = 3;
	private readonly List<float> _expiresAt = new();
	public int Count => _expiresAt.Count;

	public void Advance(float now)
	{
		if (!float.IsFinite(now))
		{
			throw new ArgumentOutOfRangeException(nameof(now));
		}

		_expiresAt.RemoveAll(expiry => expiry <= now);
	}

	public bool Apply(DamageEffectSettings settings, float now)
	{
		if (settings == null || !settings.HasInstability || settings.Type != GameDamageType.Plasma)
		{
			throw new ArgumentException("Plasma instability requires validated plasma charge settings.", nameof(settings));
		}

		Advance(now);
		_expiresAt.Add(now + settings.ChargeDuration);
		if (_expiresAt.Count < ChargesToRupture)
		{
			return false;
		}

		_expiresAt.Clear();
		return true;
	}

	public void Clear()
	{
		_expiresAt.Clear();
	}
}

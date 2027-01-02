using System;

public sealed class GameBulletModifiers
{
	public float CriticalDamageMultiplier { get; init; } = 1f;
	public bool Splash { get; init; }
	public float SplashDamageMultiplier { get; init; }
	public int AdditionalTargets { get; init; }
	public float SlowDuration { get; init; }
}

/// <summary>Shot rules rolled by the shooter and shared by gameplay and deterministic tests.</summary>
public static class GameShotModifiers
{
	public const float MaximumFanDegrees = 120f;
	private const float BaseSplashDamageMultiplier = 0.25f;
	public const float SplashRadius = 120f;
	public const float SlowMultiplier = 0.5f;
	public const float BaseCritChance = 0.05f;
	public const float BaseCritDamage = 2f;
	/// <summary>Trigger pulls between power shots before any upgrade; each Power Shot pick shortens it by one.</summary>
	public const int BasePowerShotInterval = 6;

	public static float CritChance(Func<GameModifier, int> stacks)
	{
		var bonus = ModifierCatalog.Bonus(GameModifier.CritChance, stacks);
		return MathF.Min(1f, BaseCritChance + bonus);
	}

	public static float CritDamage(Func<GameModifier, int> stacks)
	{
		var bonus = ModifierCatalog.Bonus(GameModifier.CritDamage, stacks);
		return BaseCritDamage + bonus;
	}

	public static float SplashDamageMultiplier(Func<GameModifier, int> stacks)
	{
		var bonus = ModifierCatalog.Bonus(GameModifier.SplashDamage, stacks);
		return MathF.Min(0.75f, BaseSplashDamageMultiplier * (1f + bonus));
	}

	public static bool Roll(float chance, Func<float> random)
	{
		if (!float.IsFinite(chance) || chance < 0f || chance > 1f)
		{
			throw new ArgumentOutOfRangeException(nameof(chance));
		}
		if (chance == 0f)
		{
			return false;
		}

		ArgumentNullException.ThrowIfNull(random);
		var roll = random();
		if (!float.IsFinite(roll) || roll < 0f || roll > 1f)
		{
			throw new ArgumentOutOfRangeException(nameof(random), "Shot rolls must be between zero and one.");
		}

		return chance == 1f || roll < chance;
	}

	public static float Chance(GameModifier modifier, Func<GameModifier, int> stacks)
	{
		var bonus = ModifierCatalog.Bonus(modifier, stacks);
		return MathF.Min(1f, bonus);
	}

	/// <summary>
	/// Yaw offset of one bullet in an evenly spaced fan. Bonus bullets widen the fan instead of packing it tighter,
	/// up to <see cref="MaximumFanDegrees"/>.
	/// </summary>
	public static float BulletAngle(
		int index,
		int bulletCount,
		int baseBulletCount,
		float spreadDegrees
	)
	{
		if (bulletCount <= 1)
		{
			return 0f;
		}

		var baseGapCount = Math.Max(1, baseBulletCount - 1);
		var widenedDegrees = spreadDegrees * (bulletCount - 1) / baseGapCount;
		var maximumDegrees = MathF.Max(spreadDegrees, MaximumFanDegrees);
		var fanDegrees = MathF.Min(widenedDegrees, maximumDegrees);
		return fanDegrees * ((float)index / (bulletCount - 1) - 0.5f);
	}

	public static int ExtraBulletCount(Func<GameModifier, int> stacks, Func<float> random)
	{
		var chance = Chance(GameModifier.ExtraBullets, stacks);
		return Roll(chance, random) ? stacks(GameModifier.ExtraBullets) : 0;
	}

	public static GameBulletModifiers CaptureBullet(Func<GameModifier, int> stacks, Func<float> random)
	{
		var splashChance = Chance(GameModifier.SplashChance, stacks);
		var splash = Roll(splashChance, random);
		var splashDamageMultiplier = SplashDamageMultiplier(stacks);
		var pierceChance = Chance(GameModifier.PierceChance, stacks);
		var piercing = Roll(pierceChance, random);
		var extraTargets = ModifierCatalog.Bonus(GameModifier.PierceTargets, stacks);
		var slowDuration = ModifierCatalog.Bonus(GameModifier.SlowingRounds, stacks);
		var critChance = CritChance(stacks);
		var critical = Roll(critChance, random);
		var critDamage = CritDamage(stacks);
		return new GameBulletModifiers
		{
			CriticalDamageMultiplier = critical ? critDamage : 1f,
			Splash = splash,
			SplashDamageMultiplier = splashDamageMultiplier,
			AdditionalTargets = piercing ? 1 + (int)extraTargets : 0,
			SlowDuration = slowDuration
		};
	}

	public static float DamageMultiplier(
		Func<GameModifier, int> stacks,
		ref int shotsSincePowerShot
	)
	{
		var damageBonus = ModifierCatalog.Bonus(GameModifier.AttackDamage, stacks);
		var multiplier = 1f + damageBonus;
		var ranks = (int)ModifierCatalog.Bonus(GameModifier.EmpoweredShots, stacks);
		if (ranks == 0)
		{
			shotsSincePowerShot = 0;
			return multiplier;
		}

		shotsSincePowerShot++;
		if (shotsSincePowerShot >= BasePowerShotInterval - ranks)
		{
			shotsSincePowerShot = 0;
			multiplier *= 2f;
		}

		return multiplier;
	}
}

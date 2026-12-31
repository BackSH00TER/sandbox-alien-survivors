using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;

public enum DamageEffectStat
{
	ApplicationChance,
	Duration,
	DamagePerSecond,
	MaxStacks,
	SpreadChance,
	InstantDamage,
	ChainChance,
	MaxChains,
	RuptureDamage,
	ChargeDuration
}

public sealed class DamageEffectDefinition
{
	public GameDamageType Type { get; init; }
	public GameModifier? Unlock { get; init; }
	public GameModifier? SpreadUnlock { get; init; }
	public Color BulletColor { get; init; }
	public float DrawWeight { get; init; } = 1f;
	public float ApplicationChance { get; init; }
	public float Duration { get; init; }
	public float DamagePerSecond { get; init; }
	public int MaxStacks { get; init; } = 1;
	public float SpreadChance { get; init; }
	public float SpreadRadius { get; init; }
	public float InstantDamage { get; init; }
	public float BlastRadius { get; init; }
	public float RuptureDamage { get; init; }
	public float ChargeDuration { get; init; }
	// Omitted chain values default to zero, disabling chains without requiring nullable fields.
	public float ChainChance { get; init; }
	public int MaxChains { get; init; }
	public float ChainRadius { get; init; }
	public float ChainRadiusPerAdditionalChain { get; init; }
	public float ChainDamageFalloff { get; init; }
	public float MinimumChainDamageMultiplier { get; init; } = 0.1f;

	/// <summary>Builds a shot's immutable effect settings from the base values and the player's upgrade picks.</summary>
	public DamageEffectSettings Resolve(Func<GameModifier, int> getModifierPickCount)
	{
		// Sum each matching upgrade's increment multiplied by its pick count.
		// These are player upgrade picks, not the timed effect stacks currently on an enemy.
		float UpgradeBonus(DamageEffectStat stat)
		{
			return ModifierCatalog.All
				.Where(modifier => modifier.EffectType == Type && modifier.EffectStat == stat)
				.Sum(modifier => modifier.Amount * getModifierPickCount(modifier.Id));
		}

		var spreadUnlocked = SpreadUnlock.HasValue && getModifierPickCount(SpreadUnlock.Value) > 0;
		var applicationChance = ApplicationChance + UpgradeBonus(DamageEffectStat.ApplicationChance);
		var spreadChance = SpreadChance + UpgradeBonus(DamageEffectStat.SpreadChance);
		var chainChance = ChainChance + UpgradeBonus(DamageEffectStat.ChainChance);
		var effectiveSpreadChance = 0f;
		if (spreadUnlocked)
		{
			effectiveSpreadChance = Math.Clamp(
				value: spreadChance,
				min: 0f,
				max: 1f
			);
		}
		var duration = Duration + UpgradeBonus(DamageEffectStat.Duration);
		var damagePerSecond = DamagePerSecond + UpgradeBonus(DamageEffectStat.DamagePerSecond);
		var maxStacks = MaxStacks + (int)UpgradeBonus(DamageEffectStat.MaxStacks);
		var instantDamage = InstantDamage + UpgradeBonus(DamageEffectStat.InstantDamage);
		var ruptureDamage = RuptureDamage + UpgradeBonus(DamageEffectStat.RuptureDamage);
		var chargeDuration = ChargeDuration + UpgradeBonus(DamageEffectStat.ChargeDuration);
		var additionalChains = (int)UpgradeBonus(DamageEffectStat.MaxChains);
		var maxChains = MaxChains + additionalChains;
		var chainRadius = ChainRadius + additionalChains * ChainRadiusPerAdditionalChain;
		var effectiveApplicationChance = Math.Clamp(
			value: applicationChance,
			min: 0f,
			max: 1f
		);
		var effectiveChainChance = Math.Clamp(
			value: chainChance,
			min: 0f,
			max: 1f
		);

		return new DamageEffectSettings(
			type: Type,
			applicationChance: effectiveApplicationChance,
			duration: duration,
			damagePerSecond: damagePerSecond,
			maxStacks: maxStacks,
			spreadChance: effectiveSpreadChance,
			spreadRadius: SpreadRadius,
			instantDamage: instantDamage,
			chainChance: effectiveChainChance,
			maxChains: maxChains,
			chainRadius: chainRadius,
			chainDamageFalloff: ChainDamageFalloff,
			minimumChainDamageMultiplier: MinimumChainDamageMultiplier,
			blastRadius: BlastRadius,
			ruptureDamage: ruptureDamage,
			chargeDuration: chargeDuration
		);
	}
}

public static class DamageEffectCatalog
{
	public const float DefaultExplosionFuseDuration = 1.5f;
	public const float DefaultExplosionBlastRadius = 100f;
	public const float DefaultExplosionBlastDamage = 40f;

	// Only implemented effects belong here; enum entries alone never enter the bullet draw.
	[field: SkipHotload]
	public static IReadOnlyList<DamageEffectDefinition> All { get; } = new[]
	{
		new DamageEffectDefinition
		{
			Type = GameDamageType.Fire,
			Unlock = GameModifier.FireRounds,
			SpreadUnlock = GameModifier.FireSpread,
			BulletColor = new Color(1f, 0.25f, 0.05f),
			ApplicationChance = 0.5f,
			Duration = 5f,
			DamagePerSecond = 20f,
			SpreadChance = 0.5f,
			SpreadRadius = 120f
		},
		new DamageEffectDefinition
		{
			Type = GameDamageType.Electricity,
			Unlock = GameModifier.ShockRounds,
			BulletColor = new Color(
				r: 0.15f,
				g: 0.7f,
				b: 1f
			),
			ApplicationChance = 0.5f,
			InstantDamage = 10f,
			ChainChance = 0.5f,
			MaxChains = 1,
			ChainRadius = 180f,
			ChainRadiusPerAdditionalChain = 60f,
			ChainDamageFalloff = 0.1f,
			MinimumChainDamageMultiplier = 0.1f
		},
		new DamageEffectDefinition
		{
			Type = GameDamageType.Explosive,
			BulletColor = new Color(
				r: 1f,
				g: 0.3f,
				b: 0.02f
			),
			ApplicationChance = 1f,
			Duration = DefaultExplosionFuseDuration,
			InstantDamage = DefaultExplosionBlastDamage,
			BlastRadius = DefaultExplosionBlastRadius
		},
		new DamageEffectDefinition
		{
			Type = GameDamageType.Plasma,
			Unlock = GameModifier.PlasmaRounds,
			BulletColor = new Color(
				r: 0.65f,
				g: 0.2f,
				b: 1f
			),
			ApplicationChance = 0.25f,
			InstantDamage = 15f,
			RuptureDamage = 30f,
			ChargeDuration = 3f
		}
	};

	public static DamageEffectDefinition Get(GameDamageType type) => All.First(effect => effect.Type == type);

	/// <summary>Chooses one unlocked effect, then rolls its application chance; a failed roll leaves the bullet physical.</summary>
	public static DamageEffectSettings Roll(Func<GameModifier, int> getModifierPickCount, Func<float> random)
	{
		var unlockedEffects = All
			.Where(effect => effect.Unlock.HasValue && getModifierPickCount(effect.Unlock.Value) > 0)
			.ToList();
		if (unlockedEffects.Count == 0)
		{
			return null;
		}

		// Only the chosen type gets a chance check; do not retry another effect when it fails.
		var definition = WeightedDraw.Pick(unlockedEffects, effect => effect.DrawWeight, random());
		var settings = definition.Resolve(getModifierPickCount);
		return settings.ApplicationChance >= 1f || random() < settings.ApplicationChance ? settings : null;
	}
}

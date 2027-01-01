using System;
using System.Globalization;

/// <summary>Player values that upgrade previews start from. Weapon values are null while no weapon is held.</summary>
public readonly record struct ModifierStatSources(
	float MaxHealth,
	float? WeaponDamage,
	float? WeaponFireRate,
	float MinimumAttackInterval,
	int ForceFieldCapacity = 3,
	float ForceFieldRechargeSeconds = 8f
);

/// <summary>The stat an upgrade improves, with its value now and after picking it.</summary>
public readonly record struct ModifierStatPreview(
	string Label,
	string Before,
	string After,
	string Detail = ""
)
{
	/// <summary>Uses the same formulas as gameplay, so the numbers on a card are the ones the player gets.</summary>
	public static ModifierStatPreview Create(
		GameModifier modifier,
		Func<GameModifier, int> stacks,
		ModifierStatSources sources
	)
	{
		int StacksAfterPick(GameModifier id)
		{
			return id == modifier ? stacks(id) + 1 : stacks(id);
		}

		var before = Read(
			modifier: modifier,
			stacks: stacks,
			sources: sources
		);
		var after = Read(
			modifier: modifier,
			stacks: StacksAfterPick,
			sources: sources
		);
		// Max health also changes outside upgrades, so it is read from the player instead of counted from picks.
		if (modifier == GameModifier.Vitality)
		{
			var amount = ModifierCatalog.Get(modifier).Amount;
			after = after with { Value = Number(sources.MaxHealth + amount) };
		}

		return new ModifierStatPreview(
			Label: after.Label,
			Before: before.Value,
			After: after.Value,
			Detail: after.Detail
		);
	}

	private readonly record struct Reading(string Label, string Value, string Detail = "");

	private static Reading Read(
		GameModifier modifier,
		Func<GameModifier, int> stacks,
		ModifierStatSources sources
	)
	{
		var fire = ResolveEffect(
			type: GameDamageType.Fire,
			unlock: GameModifier.FireRounds,
			stacks: stacks
		);
		var shock = ResolveEffect(
			type: GameDamageType.Electricity,
			unlock: GameModifier.ShockRounds,
			stacks: stacks
		);
		var plasma = ResolveEffect(
			type: GameDamageType.Plasma,
			unlock: GameModifier.PlasmaRounds,
			stacks: stacks
		);
		var bonus = ModifierCatalog.Bonus(modifier, stacks);
		return modifier switch
		{
			GameModifier.AttackSpeed => new("Fire rate", FireRate(stacks: stacks, sources: sources)),
			GameModifier.Vitality => new("Max health", Number(sources.MaxHealth)),
			GameModifier.FireRounds => new("Burn chance", Percent(fire?.ApplicationChance ?? 0f)),
			GameModifier.FireApplicationChance => new("Burn chance", Percent(fire?.ApplicationChance ?? 0f)),
			GameModifier.FireDuration => new("Burn time", Seconds(fire?.Duration ?? 0f)),
			GameModifier.FireDamage => new("Burn damage", PerSecond(fire?.DamagePerSecond ?? 0f)),
			GameModifier.FireStacks => new("Burn stacks", Number(fire?.MaxStacks ?? 0)),
			GameModifier.FireSpread => new("Fire spread", Percent(fire?.SpreadChance ?? 0f)),
			GameModifier.FireSpreadChance => new("Fire spread", Percent(fire?.SpreadChance ?? 0f)),
			GameModifier.ExtraOption => new("Upgrade choices", Number(ModifierCatalog.OfferSize(stacks))),
			GameModifier.Vacuum => new("XP range", Percent(ModifierCatalog.ExperienceCollectionRangeMultiplier(stacks))),
			GameModifier.ShockRounds => new("Shock chance", Percent(shock?.ApplicationChance ?? 0f)),
			GameModifier.ShockApplicationChance => new("Shock chance", Percent(shock?.ApplicationChance ?? 0f)),
			GameModifier.ShockDamage => new("Shock damage", Number(shock?.InstantDamage ?? 0f)),
			GameModifier.ShockChainChance => new("Chain chance", Percent(shock?.ChainChance ?? 0f)),
			GameModifier.ShockChains => new("Chain targets", Number(shock?.MaxChains ?? 0)),
			GameModifier.PlasmaRounds => new("Plasma chance", Percent(plasma?.ApplicationChance ?? 0f)),
			GameModifier.PlasmaApplicationChance => new("Plasma chance", Percent(plasma?.ApplicationChance ?? 0f)),
			GameModifier.PlasmaDamage => new("Plasma damage", Number(plasma?.InstantDamage ?? 0f)),
			GameModifier.PlasmaRuptureDamage => new("Rupture damage", Number(plasma?.RuptureDamage ?? 0f)),
			GameModifier.PlasmaChargeDuration => new("Charge time", Seconds(plasma?.ChargeDuration ?? 0f)),
			GameModifier.AttackDamage => new("Damage", sources.WeaponDamage.HasValue
				? Number(sources.WeaponDamage.Value * (1f + bonus))
				: Percent(1f + bonus)),
			GameModifier.MoveSpeed => new("Move speed", Percent(1f + bonus)),
			GameModifier.HealthPickupBonus => new("Health pickups", Percent(1f + bonus)),
			GameModifier.HealthRegeneration => new("Health regen", PerSecond(bonus)),
			GameModifier.ArmorPickupBonus => new("Armor pickups", Percent(1f + bonus)),
			GameModifier.SplashChance => new("Splash chance", Percent(GameShotModifiers.Chance(modifier, stacks))),
			GameModifier.SplashDamage => new("Splash damage", Percent(GameShotModifiers.SplashDamageMultiplier(stacks))),
			GameModifier.PierceChance => new("Pierce chance", Percent(GameShotModifiers.Chance(modifier, stacks))),
			GameModifier.PierceTargets => new("Enemies pierced", Number(1f + bonus)),
			GameModifier.SlowingRounds => new("Slow time", Seconds(bonus)),
			GameModifier.ExtraBullets => new(
				"Bonus bullets",
				Number(stacks(modifier)),
				$"({Percent(GameShotModifiers.Chance(modifier, stacks))})"
			),
			GameModifier.EmpoweredShots => new("Shots per 2x hit", bonus > 0f
				? Number(GameShotModifiers.BasePowerShotInterval - bonus)
				: "Off"),
			GameModifier.CritChance => new("Crit chance", Percent(GameShotModifiers.CritChance(stacks))),
			GameModifier.CritDamage => new("Crit damage", Percent(GameShotModifiers.CritDamage(stacks))),
			GameModifier.PlasmaRounds or GameModifier.PlasmaApplicationChance => new("Plasma chance", Percent(plasma?.ApplicationChance ?? 0f)),
			GameModifier.PlasmaDamage => new("Plasma impact", Number(plasma?.InstantDamage ?? 0f)),
			GameModifier.PlasmaRuptureDamage => new("Plasma rupture", Number(plasma?.RuptureDamage ?? 0f)),
			GameModifier.PlasmaChargeDuration => new("Charge time", Seconds(plasma?.ChargeDuration ?? 0f)),
			GameModifier.ForceField => new(
				Label: "Shield hits",
				Value: stacks(modifier) > 0 ? Number(sources.ForceFieldCapacity) : "0",
				Detail: $"{Seconds(sources.ForceFieldRechargeSeconds)} recharge"
			),
			_ => throw new ArgumentOutOfRangeException(nameof(modifier), "Every upgrade needs a stat preview.")
		};
	}

	private static DamageEffectSettings ResolveEffect(
		GameDamageType type,
		GameModifier unlock,
		Func<GameModifier, int> stacks
	)
	{
		return stacks(unlock) > 0 ? DamageEffectCatalog.Get(type).Resolve(stacks) : null;
	}

	private static string FireRate(Func<GameModifier, int> stacks, ModifierStatSources sources)
	{
		var multiplier = ModifierCatalog.AttackRateMultiplier(stacks);
		if (!sources.WeaponFireRate.HasValue)
		{
			return Percent(multiplier);
		}

		var interval = MathF.Max(sources.MinimumAttackInterval, 1f / (sources.WeaponFireRate.Value * multiplier));
		return PerSecond(1f / interval);
	}

	private static string Number(float value) => value.ToString("0.#", CultureInfo.InvariantCulture);
	private static string Percent(float value) => $"{Number(value * 100f)}%";
	private static string Seconds(float value) => $"{Number(value)}s";
	private static string PerSecond(float value) => $"{Number(value)}/s";
}

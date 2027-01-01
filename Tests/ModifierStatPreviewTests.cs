using System;
using System.Collections.Generic;

internal static class ModifierStatPreviewTests
{
	private static readonly ModifierStatSources Sources = new(
		MaxHealth: 200f,
		WeaponDamage: 10f,
		WeaponFireRate: 2f,
		MinimumAttackInterval: 0.2f
	);

	internal static void EveryUpgradeShowsAChange()
	{
		foreach (var definition in ModifierCatalog.All)
		{
			var picks = new Dictionary<GameModifier, int>();
			foreach (var prerequisite in definition.Prerequisites)
			{
				picks[prerequisite] = 1;
				foreach (var earlier in ModifierCatalog.Get(prerequisite).Prerequisites)
				{
					picks[earlier] = 1;
				}
			}

			var preview = Preview(modifier: definition.Id, picks: picks);
			Check(!string.IsNullOrWhiteSpace(preview.Label), $"{definition.Id} needs a stat label.");
			Check(preview.Before != preview.After, $"{definition.Id} must show a change, not {preview.Before} twice.");
		}
	}

	internal static void ValuesMatchGameplay()
	{
		var none = new Dictionary<GameModifier, int>();
		Shows(
			preview: Preview(GameModifier.AttackDamage, none),
			before: "10",
			after: "15"
		);
		Shows(
			preview: Preview(GameModifier.AttackSpeed, none),
			before: "2/s",
			after: "3/s"
		);
		Shows(
			preview: Preview(GameModifier.Vitality, none),
			before: "200",
			after: "300"
		);
		Shows(
			preview: Preview(GameModifier.CritChance, none),
			before: "5%",
			after: "25%"
		);
		Shows(
			preview: Preview(GameModifier.FireRounds, none),
			before: "0%",
			after: "50%"
		);
		Shows(
			preview: Preview(GameModifier.EmpoweredShots, none),
			before: "Off",
			after: "5"
		);
		Shows(
			preview: Preview(GameModifier.PlasmaRounds, none),
			before: "0%",
			after: "25%"
		);

		var owned = new Dictionary<GameModifier, int>
		{
			[GameModifier.AttackSpeed] = 2,
			[GameModifier.CritChance] = 4,
			[GameModifier.EmpoweredShots] = 1,
			[GameModifier.ShockRounds] = 1,
			[GameModifier.PlasmaRounds] = 1,
			[GameModifier.ExtraBullets] = 1
		};
		// Three picks reach 5 shots a second, which is also the weapon speed limit here.
		Shows(
			preview: Preview(GameModifier.AttackSpeed, owned),
			before: "4/s",
			after: "5/s"
		);
		Shows(
			preview: Preview(GameModifier.CritChance, owned),
			before: "85%",
			after: "100%"
		);
		Shows(
			preview: Preview(GameModifier.EmpoweredShots, owned),
			before: "5",
			after: "4"
		);
		Shows(
			preview: Preview(GameModifier.ShockDamage, owned),
			before: "10",
			after: "20"
		);
		Shows(
			preview: Preview(GameModifier.PlasmaApplicationChance, owned),
			before: "25%",
			after: "50%"
		);
		Shows(
			preview: Preview(GameModifier.PlasmaDamage, owned),
			before: "15",
			after: "20"
		);
		Shows(
			preview: Preview(GameModifier.PlasmaRuptureDamage, owned),
			before: "30",
			after: "40"
		);
		Shows(
			preview: Preview(GameModifier.PlasmaChargeDuration, owned),
			before: "3s",
			after: "4s"
		);
		var bullets = Preview(GameModifier.ExtraBullets, owned);
		Shows(
			preview: bullets,
			before: "1",
			after: "2"
		);
		Check(bullets.Detail == "(100%)", "Bonus bullets must also show their new chance.");

		var unarmed = ModifierStatPreview.Create(
			modifier: GameModifier.AttackDamage,
			stacks: _ => 0,
			sources: Sources with { WeaponDamage = null }
		);
		Shows(
			preview: unarmed,
			before: "100%",
			after: "150%"
		);
		var tunedShield = ModifierStatPreview.Create(
			modifier: GameModifier.ForceField,
			stacks: _ => 0,
			sources: Sources with { ForceFieldCapacity = 5, ForceFieldRechargeSeconds = 12f }
		);
		Shows(
			preview: tunedShield,
			before: "0",
			after: "5"
		);
		Check(tunedShield.Detail == "12s recharge", "Shield cards must show the player's actual tuning.");
		var plasmaUnlock = Preview(GameModifier.PlasmaRounds, none);
		Shows(
			preview: plasmaUnlock,
			before: "0%",
			after: "25%"
		);
		var plasmaOwned = new Dictionary<GameModifier, int>
		{
			[GameModifier.PlasmaRounds] = 1
		};
		var plasmaImpact = Preview(GameModifier.PlasmaDamage, plasmaOwned);
		Shows(
			preview: plasmaImpact,
			before: "15",
			after: "20"
		);
		var plasmaRupture = Preview(GameModifier.PlasmaRuptureDamage, plasmaOwned);
		Shows(
			preview: plasmaRupture,
			before: "30",
			after: "40"
		);
		var plasmaDuration = Preview(GameModifier.PlasmaChargeDuration, plasmaOwned);
		Shows(
			preview: plasmaDuration,
			before: "3s",
			after: "4s"
		);
	}

	private static ModifierStatPreview Preview(GameModifier modifier, IReadOnlyDictionary<GameModifier, int> picks)
	{
		return ModifierStatPreview.Create(
			modifier: modifier,
			stacks: id => picks.TryGetValue(id, out var count) ? count : 0,
			sources: Sources
		);
	}

	private static void Shows(
		ModifierStatPreview preview,
		string before,
		string after
	)
	{
		Check(
			condition: preview.Before == before && preview.After == after,
			message: $"{preview.Label} showed {preview.Before} to {preview.After}, expected {before} to {after}."
		);
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

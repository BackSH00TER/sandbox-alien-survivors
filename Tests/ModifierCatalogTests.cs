using System;
using System.Collections.Generic;
using System.Linq;

internal static class ModifierCatalogTests
{
	internal static void Coverage()
	{
		var ids = Enum.GetValues<GameModifier>();
		var catalogIds = ModifierCatalog.All.Select(definition => definition.Id);
		Check(catalogIds.SequenceEqual(ids), "Every modifier needs one ordered definition.");
		for (int index = 0; index < ids.Length; index++)
		{
			var expectedId = index + 1;
			if (index == 0)
			{
				expectedId = 0;
			}
			if (ids[index] == GameModifier.ForceField)
			{
				expectedId = 40;
			}
			Check((int)ids[index] == expectedId, "Existing synchronized modifier IDs must remain stable; ID 1 is retired.");
		}
		Check(!Enum.IsDefined((GameModifier)1), "Long Reach's retired ID must not be reused.");
		Reject<ArgumentOutOfRangeException>(() => ModifierCatalog.Get((GameModifier)1));

		foreach (var definition in ModifierCatalog.All)
		{
			var lookup = ModifierCatalog.Get(definition.Id);
			Check(ReferenceEquals(definition, lookup), "Lookup must return the shared definition.");
			Check(!string.IsNullOrWhiteSpace(definition.Name) && !string.IsNullOrWhiteSpace(definition.Icon)
				&& !string.IsNullOrWhiteSpace(definition.Description), "Every modifier needs presentation metadata.");
			var rarity = ModifierCatalog.GetRarity(definition.Rarity);
			Check(rarity.Chance > 0f, "Every current modifier must belong to an enabled rarity.");
			var expectedRarity = definition.Id is GameModifier.ExtraOption or GameModifier.ForceField
				|| definition.EffectType == GameDamageType.Plasma
				? GameRarity.Rare : GameRarity.Common;
			Check(definition.Rarity == expectedRarity, "More Choices, Alien Force Field and plasma upgrades must be rare; existing upgrades stay common.");
			if (definition.EffectType.HasValue)
			{
				Check(definition.InventoryClass == "damage-effect", "Damage upgrades must retain their inventory class.");
			}
		}

		var rarityIds = ModifierCatalog.Rarities.Select(rarity => rarity.Id);
		var expectedRarityIds = Enum.GetValues<GameRarity>();
		Check(rarityIds.SequenceEqual(expectedRarityIds), "Every rarity needs one ordered definition.");
		float totalChance = ModifierCatalog.Rarities.Sum(rarity => rarity.Chance);
		Near(totalChance, 1f);
		var common = ModifierCatalog.GetRarity(GameRarity.Common);
		var rare = ModifierCatalog.GetRarity(GameRarity.Rare);
		Near(common.Chance, 0.9f);
		Near(rare.Chance, 0.1f);
		foreach (var rarity in ModifierCatalog.Rarities.Where(rarity => rarity.Id is not GameRarity.Common and not GameRarity.Rare))
		{
			Near(rarity.Chance, 0f);
		}
	}

	internal static void Rarities()
	{
		var ids = Enum.GetValues<GameModifier>();
		var counts = ids.ToDictionary(id => id, _ => 0);
		var commonCount = ModifierCatalog.All.Count(definition => definition.Rarity == GameRarity.Common && definition.IsAvailable(_ => 0));
		var rareCount = ModifierCatalog.All.Count(definition => definition.Rarity == GameRarity.Rare && definition.IsAvailable(_ => 0));
		var itemResolution = commonCount * rareCount * 100;
		for (int rarity = 0; rarity < 100; rarity++)
		{
			for (int item = 0; item < itemResolution; item++)
			{
				var first = FirstDraw(
					stacks: _ => 0,
					rarityRoll: rarity / 100f,
					itemRoll: item / (float)itemResolution
				);
				counts[first]++;
			}
		}

		foreach (var definition in ModifierCatalog.All)
		{
			int expected = 0;
			if (definition.IsAvailable(_ => 0))
			{
				expected = definition.Rarity == GameRarity.Rare ? itemResolution * 10 / rareCount : 9000 * rareCount;
			}
			Check(counts[definition.Id] == expected, $"Unexpected exact first-card probability for {definition.Id}.");
		}

		var lastCommon = FirstDraw(
			stacks: _ => 0,
			rarityRoll: 0.89999f,
			itemRoll: 1f
		);
		Check(lastCommon == GameModifier.CritDamage, "The common upper boundary must select its last eligible item.");
		var firstRare = FirstDraw(
			stacks: _ => 0,
			rarityRoll: 0.9f,
			itemRoll: 0f
		);
		Check(firstRare == GameModifier.ExtraOption, "The rare lower boundary must be inclusive.");
		var secondCommon = FirstDraw(
			stacks: _ => 0,
			rarityRoll: 0f,
			itemRoll: 1.5f / commonCount
		);
		Check(secondCommon == GameModifier.Vitality, "Items within the common bucket must be uniform.");
		var unlockedRare = FirstDraw(
			stacks: id => id is GameModifier.FireRounds or GameModifier.FireSpread ? 1 : 0,
			rarityRoll: 0.9f,
			itemRoll: 1f
		);
		Check(unlockedRare == GameModifier.ForceField, "Unlocking more common upgrades must not change the rare bucket.");

		var random = new Random(101);
		const int trials = 20000;
		int rareOffers = 0;
		for (int trial = 0; trial < trials; trial++)
		{
			var offer = ModifierCatalog.RollOffer(_ => 0, () => (float)random.NextDouble());
			if (offer.Any(id => ModifierCatalog.Get(id).Rarity == GameRarity.Rare))
			{
				rareOffers++;
			}
		}
		float frequency = (float)rareOffers / trials;
		Check(MathF.Abs(frequency - 0.271f) < 0.015f, $"Expected 1 - 0.9^3 rare offers, got {frequency:P2}.");
	}

	internal static void Categories()
	{
		foreach (var definition in ModifierCatalog.All)
		{
			var expected = definition.Id switch
			{
				GameModifier.Vitality or GameModifier.HealthPickupBonus or GameModifier.HealthRegeneration => ModifierCategory.Health,
				GameModifier.FireRounds or GameModifier.FireApplicationChance or GameModifier.FireDuration
					or GameModifier.FireDamage or GameModifier.FireStacks or GameModifier.FireSpread
					or GameModifier.FireSpreadChance => ModifierCategory.Fire,
				GameModifier.ShockRounds or GameModifier.ShockApplicationChance or GameModifier.ShockDamage
					or GameModifier.ShockChainChance or GameModifier.ShockChains => ModifierCategory.Lightning,
				GameModifier.CritChance or GameModifier.CritDamage => ModifierCategory.Critical,
				GameModifier.AttackDamage or GameModifier.AttackSpeed => ModifierCategory.Base,
				GameModifier.PlasmaRounds or GameModifier.PlasmaApplicationChance or GameModifier.PlasmaDamage
					or GameModifier.PlasmaRuptureDamage or GameModifier.PlasmaChargeDuration => ModifierCategory.Plasma,
				_ => ModifierCategory.Other
			};
			Check(definition.Category == expected, $"Unexpected category for {definition.Id}.");
		}

		var catalogFields = typeof(ModifierCatalog).GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
		foreach (var fieldName in new[] { "Definitions", "ById" })
		{
			var field = catalogFields.Single(item => item.Name == fieldName);
			var rebuildsOnHotload = field.IsDefined(typeof(Sandbox.SkipHotloadAttribute), inherit: false);
			Check(rebuildsOnHotload, "Modifier definitions and their lookup must rebuild together on hotload.");
		}
	}

	internal static void EmptyBuckets()
	{
		var rareFirst = ModifierCatalog.RollOffer(id => id == GameModifier.ExtraOption ? 1 : 0, () => 1f);
		var fourthRarity = ModifierCatalog.Get(rareFirst[3]).Rarity;
		Check(rareFirst[0] == GameModifier.ForceField && rareFirst[1] == GameModifier.PlasmaRounds
			&& rareFirst[2] == GameModifier.ExtraOption && fourthRarity == GameRarity.Common
			&& rareFirst.Distinct().Count() == 4,
			"Exhausting rare cards must renormalize subsequent draws to common.");

		int CappedRare(GameModifier id)
		{
			return id == GameModifier.ExtraOption ? 5 : CappedNewModifier(id);
		}
		var onlyCommon = ModifierCatalog.RollOffer(CappedRare, () => 1f);
		Check(onlyCommon.Count == 5 && onlyCommon.All(id => ModifierCatalog.Get(id).Rarity == GameRarity.Common),
			"A capped rare bucket must not stall or shorten a full-pool offer.");
		Check(!ModifierCatalog.HasAlternativeOffer(CappedRare, onlyCommon), "A full eligible pool has no reroll alternative.");

		int Expanded(GameModifier id)
		{
			return id == GameModifier.ExtraOption ? 4 : CappedNewModifier(id);
		}
		var commonFirst = ModifierCatalog.RollOffer(Expanded, () => 0f);
		Check(commonFirst.Count == 6 && commonFirst[^1] == GameModifier.ExtraOption,
			"Exhausting all common cards must leave the rare bucket drawable.");

		int FiveSlots(GameModifier id)
		{
			return id == GameModifier.ExtraOption ? 2 : CappedNewModifier(id);
		}
		var previous = ModifierCatalog.RollOffer(FiveSlots, () => 0f);
		var rerolled = ModifierCatalog.RollOffer(
			getModifierPickCount: FiveSlots,
			random: () => 0f,
			previousOffer: previous
		);
		Check(!previous.Contains(GameModifier.ExtraOption) && rerolled.Contains(GameModifier.ExtraOption),
			"A forced reroll replacement with only a rare alternative must renormalize to rare.");
		Check(rerolled.Count == 5 && rerolled.Distinct().Count() == 5, "Replacement must preserve size and distinctness.");
	}

	private static int CappedNewModifier(GameModifier id)
	{
		return id >= GameModifier.AttackDamage ? ModifierCatalog.Get(id).MaxPicks : 0;
	}

	internal static void Effects()
	{
		var recipient = new TestRecipient();
		var attackSpeed = ModifierCatalog.Get(GameModifier.AttackSpeed);
		attackSpeed.ApplyTo(recipient);
		Check(recipient.ModifierStacks(GameModifier.AttackSpeed) == 1, "Attack speed must add a stack.");
		float attackRateMultiplier = ModifierCatalog.AttackRateMultiplier(recipient.ModifierStacks);
		Near(attackRateMultiplier, 1.5f);
		var vitality = ModifierCatalog.Get(GameModifier.Vitality);
		vitality.ApplyTo(recipient);
		Near(recipient.HealthGranted, 100f);

		foreach (var definition in ModifierCatalog.All.Where(definition => definition.Id >= GameModifier.FireRounds))
		{
			if (definition.Id == GameModifier.FireSpreadChance)
			{
				Check(recipient.ModifierStacks(GameModifier.FireSpread) == 1, "Spread prerequisite must already be applied.");
			}
			definition.ApplyTo(recipient);
			Check(recipient.ModifierStacks(definition.Id) == 1, "Every upgrade must record exactly one pick.");
		}
		Check(ModifierCatalog.OfferSize(recipient.ModifierStacks) == 4, "More Choices must affect the next offer.");
		float collectionMultiplier = ModifierCatalog.ExperienceCollectionRangeMultiplier(recipient.ModifierStacks);
		Near(collectionMultiplier, 1.5f);
		Near(recipient.HealthGranted, 100f);
		var fireRounds = ModifierCatalog.Get(GameModifier.FireRounds);
		Reject<InvalidOperationException>(() => fireRounds.ApplyTo(recipient));
		Check(recipient.ModifierStacks(GameModifier.FireRounds) == 1, "Rejected picks cannot change stack counts.");
		var locked = new TestRecipient();
		var fireDamage = ModifierCatalog.Get(GameModifier.FireDamage);
		Reject<InvalidOperationException>(() => fireDamage.ApplyTo(locked));
		Check(locked.ModifierStacks(GameModifier.FireDamage) == 0, "Locked picks cannot apply effects.");
	}

	internal static void Invalid()
	{
		Reject<ArgumentOutOfRangeException>(() => ModifierCatalog.Get((GameModifier)(-1)));
		Reject<ArgumentOutOfRangeException>(() => ModifierCatalog.GetRarity((GameRarity)(-1)));
		foreach (float roll in new[] { -0.01f, 1.01f, float.NaN, float.PositiveInfinity })
		{
			Reject<ArgumentOutOfRangeException>(() => FirstDraw(
				stacks: _ => 0,
				rarityRoll: roll,
				itemRoll: 0f
			));
			Reject<ArgumentOutOfRangeException>(() => FirstDraw(
				stacks: _ => 0,
				rarityRoll: 0f,
				itemRoll: roll
			));
		}
		Reject<InvalidOperationException>(() => ModifierCatalog.RollOffer(_ => int.MaxValue, () => 0f));
	}

	private static GameModifier FirstDraw(
		Func<GameModifier, int> stacks,
		float rarityRoll,
		float itemRoll
	)
	{
		int draws = 0;
		var offer = ModifierCatalog.RollOffer(stacks, () => draws++ % 2 == 0 ? rarityRoll : itemRoll);
		return offer[0];
	}

	private static void Reject<T>(Action action) where T : Exception
	{
		try
		{
			action();
		}
		catch (T)
		{
			return;
		}
		throw new InvalidOperationException($"Expected {typeof(T).Name}.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}

	private static void Near(float actual, float expected)
	{
		Check(MathF.Abs(actual - expected) < 0.0001f, $"Expected {expected}, got {actual}.");
	}

	private sealed class TestRecipient : IModifierRecipient
	{
		private readonly Dictionary<GameModifier, int> _stacks = new();
		public float HealthGranted { get; private set; }

		public int ModifierStacks(GameModifier modifier)
		{
			return _stacks.GetValueOrDefault(modifier);
		}

		public void AddModifierStack(GameModifier modifier)
		{
			_stacks[modifier] = ModifierStacks(modifier) + 1;
		}

		public void IncreaseMaxHealth(float amount)
		{
			Check(ModifierStacks(GameModifier.Vitality) == 1, "Vitality must record its stack before healing.");
			HealthGranted += amount;
		}
	}
}

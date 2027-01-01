using System;
using System.Linq;

internal static class LootCatalogTests
{
	internal static void Coverage()
	{
		var kinds = Enum.GetValues<LootKind>();
		Check(GameLootCatalog.All.Select(item => item.Id).SequenceEqual(kinds), "Every loot kind needs exactly one definition, preserving existing IDs.");
		foreach (var item in GameLootCatalog.All)
		{
			Check(ReferenceEquals(item, GameLootCatalog.Get(item.Id)), "Lookup must return the shared catalog entry.");
			Check(!string.IsNullOrWhiteSpace(item.Name), "Every loot item needs a name.");
			Check(item.CanBeMagnetAttracted == (item.Effect != LootEffect.Weapon), "Weapons must be excluded from the magnet.");
			if (item.Effect == LootEffect.Weapon)
			{
				Check(!string.IsNullOrWhiteSpace(item.WeaponResourcePath), "Weapon drops need a resource path.");
				Check(item.CanCollect == null && item.Collect == null, "Weapons must not have contact collection callbacks.");
			}
			else if (item.Effect != LootEffect.ReviveFlare)
			{
				Check(item.Amount > 0, "Consumable effects need positive amounts.");
			}
			if (item.Effect != LootEffect.Weapon)
			{
				Check(item.CanCollect != null && item.Collect != null, "Consumables must define eligibility and collection callbacks.");
			}
			if (item.Id is not LootKind.Flare and not LootKind.DroppedWeapon)
			{
				Check(item.Rarity.HasValue && GameLootCatalog.Rarities.Any(rarity => rarity.Id == item.Rarity),
					"Ordinary drops need a configured rarity bucket.");
			}
		}

		Check(GameLootCatalog.Get(LootKind.Health).Amount == 50, "Medkits must still heal 50.");
		var armor = GameLootCatalog.Get(LootKind.Armor);
		Check(condition: armor.Amount == 5, message: "Armor must grant five points.");
		Check(condition: armor.Name == "Armor +5", message: "Armor's display name must match its pickup amount.");
		Check(GameLootCatalog.Get(LootKind.RerollDice).Amount == 1, "Dice must still grant one reroll.");
		Check(GameLootCatalog.Get(LootKind.Rifle).WeaponSlot == LootWeaponSlot.Rifle, "Rifle must retain its crate override.");
		Check(GameLootCatalog.Get(LootKind.Shotgun).WeaponSlot == LootWeaponSlot.Shotgun, "Shotgun must retain its crate override.");
		Check(!GameLootCatalog.Get(LootKind.Flare).Rarity.HasValue, "The contextual flare must stay outside the normal rarity buckets.");
		var rarityIds = GameLootCatalog.Rarities.Select(rarity => rarity.Id);
		var expectedRarityIds = Enum.GetValues<GameRarity>();
		Check(rarityIds.SequenceEqual(expectedRarityIds), "Every rarity needs exactly one bucket definition.");
		float totalChance = GameLootCatalog.Rarities.Sum(rarity => rarity.Chance);
		float chanceDeviation = MathF.Abs(totalChance - 1f);
		Check(chanceDeviation < 0.0001f, "Rarity percentages must total 100%.");
		foreach (var rarity in GameLootCatalog.Rarities)
		{
			Check(float.IsFinite(rarity.Chance) && rarity.Chance >= 0f && rarity.Chance <= 1f,
				"Rarity probabilities must be finite and between zero and one.");
		}
	}

	internal static void Collection()
	{
		var collector = new TestCollector();
		var health = GameLootCatalog.Get(LootKind.Health);
		Check(!health.CanCollect(collector, health.Amount), "Full health must reject health attraction and collection.");
		collector.Health = 50f;
		Check(health.CanCollect(collector, health.Amount), "Injured collectors must be eligible.");
		Check(collector.EffectCalls == 0, "Eligibility callbacks must not apply effects.");
		Check(health.Collect(collector, health.Amount) && collector.Health == 100f, "Health callback must restore its configured amount.");

		var armor = GameLootCatalog.Get(LootKind.Armor);
		Check(condition: armor.Collect(collector, armor.Amount) && collector.Armor == 5, message: "An armor pickup must grant five points from zero.");
		Check(condition: armor.Collect(collector, armor.Amount) && collector.Armor == 10, message: "Another armor pickup must add five more points.");
		collector.Armor = collector.MaxArmor - 2;
		Check(armor.CanCollect(collector, armor.Amount), "Players just below the armor cap must still be eligible.");
		Check(armor.Collect(collector, armor.Amount) && collector.Armor == collector.MaxArmor, "Armor must fill up to the cap and never past it.");
		var effectCalls = collector.EffectCalls;
		Check(!armor.CanCollect(collector, armor.Amount), "Players at the armor cap must leave armor for teammates.");
		Check(!armor.Collect(collector, armor.Amount), "Direct collection must also reject armor at the cap.");
		collector.Armor = collector.MaxArmor + 1;
		Check(!armor.CanCollect(collector, armor.Amount) && !armor.Collect(collector, armor.Amount), "Armor above the cap must be rejected.");
		Check(collector.Armor == collector.MaxArmor + 1 && collector.EffectCalls == effectCalls, "Rejected armor must not change the counter or apply an effect.");

		var dice = GameLootCatalog.Get(LootKind.RerollDice);
		collector.RerollDice = int.MaxValue;
		Check(!dice.CanCollect(collector, dice.Amount), "Dice eligibility must reject counter overflow.");
		collector.RerollDice = 0;
		collector.IsRoundOver = true;
		Check(!dice.CanCollect(collector, dice.Amount), "Round-over collectors cannot receive dice.");
		collector.IsRoundOver = false;
		Check(dice.CanCollect(collector, dice.Amount), "Live-round collectors with capacity must be eligible for dice.");
		Check(dice.Collect(collector, dice.Amount) && collector.RerollDice == dice.Amount, "Dice callback must grant its configured amount.");

		var sentry = GameLootCatalog.Get(LootKind.SentryKit);
		Check(sentry.CanCollect(collector, sentry.Amount), "An empty kit slot must accept a sentry.");
		Check(sentry.Collect(collector, sentry.Amount) && collector.HasSentryKit, "Collection grants a kit, not an instant deployment.");
		Check(!sentry.CanCollect(collector, sentry.Amount), "A carried kit must reject another pickup.");
		Check(!sentry.Collect(collector, sentry.Amount), "A repeated collection cannot grant duplicate kits.");
		collector.HasSentryKit = false;
		collector.IsRoundOver = true;
		Check(!sentry.CanCollect(collector, sentry.Amount), "Round end blocks kit collection.");
		collector.IsRoundOver = false;

		var flare = GameLootCatalog.Get(LootKind.Flare);
		Check(!flare.CanCollect(collector, flare.Amount), "Flares must not be eligible when nobody is dead.");
		collector.HasDeadTeammate = true;
		Check(flare.CanCollect(collector, flare.Amount), "A dead teammate must enable flare eligibility.");
		Check(flare.Collect(collector, flare.Amount) && collector.FlaresFired == 1, "Flare callback must fire one revive flare.");

		collector.AcceptActions = false;
		foreach (var item in GameLootCatalog.All.Where(item => item.Collect != null))
		{
			Check(!item.Collect(collector, item.Amount), "Failed effect application must not report successful collection.");
		}
	}

	internal static void SharedHealth()
	{
		var collector = new TestCollector
		{
			Health = 100f,
			SurvivorHealth = 30f,
			HealthPickupMultiplier = 1.25f
		};
		var health = GameLootCatalog.Get(LootKind.Health);
		Check(health.CanCollect(collector, health.Amount), "A full-health collector must accept healing for an injured survivor.");
		var before = health.GetHeld(collector);
		Check(health.Collect(collector, health.Amount), "Shared healing must use the pickup-specific collector callback.");
		Check(collector.Health == 100f && collector.SurvivorHealth == 92.5f,
			"The pickup bonus must apply to the survivor without overflowing player health.");
		var gained = health.GetHeld(collector) - before;
		Check(gained == 62.5f, "Health pickup text must include healing applied only to survivors.");
		Check(health.Collect(collector, health.Amount) && collector.SurvivorHealth == 100f,
			"Shared healing must cap at the survivor's maximum.");
		Check(!health.CanCollect(collector, health.Amount), "Fully healed players and survivors must leave medkits on the ground.");
	}

	// A code reload can attach carried-over callbacks to the wrong items, which made dice give armor.
	internal static void RebuiltOnReload()
	{
		var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
		var itemFields = typeof(GameLootCatalog).GetFields(flags)
			.Where(field => field.FieldType.ToString().Contains(nameof(LootDefinition)))
			.ToArray();
		Check(itemFields.Length >= 4, "The check must find the item list and its lookups.");
		foreach (var field in itemFields)
		{
			var isSkipped = field.IsDefined(attributeType: typeof(Sandbox.SkipHotloadAttribute), inherit: false);
			Check(isSkipped, $"{field.Name} must be rebuilt when code reloads.");
		}
	}

	internal static void PopupTexts()
	{
		string Collected(TestCollector collector, LootKind kind)
		{
			var item = GameLootCatalog.Get(kind);
			var before = item.GetHeld?.Invoke(collector) ?? 0f;
			Check(item.Collect(collector, item.Amount), $"{kind} must collect.");
			var after = item.GetHeld?.Invoke(collector) ?? 0f;
			return GameLootCatalog.PopupText(definition: item, gained: after - before);
		}

		var collector = new TestCollector { Health = 40f, HasDeadTeammate = true };
		Check(Collected(collector, LootKind.Health) == "+50 Health", "Health text must show the healing.");
		Check(Collected(collector, LootKind.Health) == "+10 Health", "Health text must show only what was missing.");
		Check(Collected(collector, LootKind.RerollDice) == "+1 Reroll", "Dice text must show one reroll.");
		Check(collector.Armor == 0, "Dice must never give armor.");
		Check(Collected(collector, LootKind.SentryKit) == "+1 Sentry" && collector.HasSentryKit,
			"Sentry collection must show its actual one-kit gain through the shared pickup text.");
		Check(Collected(collector, LootKind.Armor) == "+5 Armor", "Armor text must show the base amount.");
		collector.Armor = collector.MaxArmor - 2;
		Check(Collected(collector, LootKind.Armor) == "+2 Armor", "Armor text must show only what fit under the cap.");
		Check(Collected(collector, LootKind.Flare) == "Flare fired", "Flares have no amount to show.");
		collector.Health = 99.9f;
		Check(Collected(collector, LootKind.Health) == "+1 Health", "Tiny amounts must not show as zero.");
	}

	internal static void Bonuses()
	{
		var collector = new TestCollector
		{
			Health = 1f,
			MaxHealth = 200f,
			HealthPickupMultiplier = 1.25f,
			ArmorPickupMultiplier = 1.25f
		};
		var health = GameLootCatalog.Get(LootKind.Health);
		Check(health.Collect(collector, health.Amount), "Boosted healing must collect.");
		Check(collector.Health == 63.5f, "One medicine pick must grant 62.5 health from a 50-health pickup.");
		collector.Health = 190f;
		Check(health.Collect(collector, health.Amount) && collector.Health == 200f, "Healing must still clamp to max health.");

		var armor = GameLootCatalog.Get(LootKind.Armor);
		Check(armor.Collect(collector, armor.Amount) && collector.Armor == 7, "One armor pick must round 6.25 up to seven.");
		collector.Armor = collector.MaxArmor - 6;
		Check(armor.Collect(collector, armor.Amount) && collector.Armor == collector.MaxArmor, "Boosted armor must stop at the cap.");
		collector.Armor = 0;
		collector.ArmorPickupMultiplier = float.MaxValue;
		Check(armor.Collect(collector, armor.Amount) && collector.Armor == collector.MaxArmor, "Amounts beyond integer capacity must be limited to the cap before casting.");
	}

	internal static void Drops()
	{
		var uncommonConsumables = GameLootCatalog.All
			.Where(item => item.Rarity == GameRarity.Uncommon && item.Effect != LootEffect.Weapon)
			.Select(item => item.Id);
		var hasArmorAndDice = uncommonConsumables.SequenceEqual(new[] { LootKind.Armor, LootKind.RerollDice });
		Check(condition: hasArmorAndDice, message: "Armor and dice must share the Uncommon supply pool.");
		var rareConsumables = GameLootCatalog.All
			.Where(item => item.Rarity == GameRarity.Rare && item.Effect != LootEffect.Weapon)
			.Select(item => item.Id);
		var hasRareSupplies = rareConsumables.SequenceEqual(new[] { LootKind.FragGrenade, LootKind.StickyGrenade, LootKind.SentryKit });
		Check(condition: hasRareSupplies, message: "Both grenades and sentry kits must share the Rare supply pool.");
		var health = GameLootCatalog.Get(LootKind.Health);
		Check(condition: health.Rarity == GameRarity.Common, message: "Health must remain Common.");
		var chances = GameLootCatalog.Rarities.Select(rarity => rarity.Chance);
		var expectedChances = new[] { 0.4f, 0.3f, 0.15f, 0.1f, 0.05f };
		var matchesRequestedChances = chances.SequenceEqual(expectedChances);
		Check(condition: matchesRequestedChances, message: "All five configured rarity chances must match the requested 40/30/15/10/5 table.");
		var counts = Enum.GetValues<LootKind>().ToDictionary(kind => kind, _ => 0);
		for (var flare = 0; flare < 100; flare++)
		{
			for (var rarity = 0; rarity < 340; rarity++)
			{
				for (var common = 0; common < 6; common++)
				{
					var item = Roll(
						flareChance: 0.25f,
						flareRoll: (flare + 0.5f) / 100f,
						rarityRoll: (rarity + 0.5f) / 340f,
						itemRoll: (common + 0.5f) / 6f
					);
					counts[item.Id]++;
				}
			}
		}

		Check(counts[LootKind.Flare] == 51000, "Flare roll must retain priority and its 25% contextual chance.");
		Check(counts[LootKind.Armor] == 27000 && counts[LootKind.RerollDice] == 27000,
			"Armor and dice retain their equal shares of Uncommon drops.");
		Check(counts[LootKind.FragGrenade] == 9000 && counts[LootKind.StickyGrenade] == 9000
			&& counts[LootKind.SentryKit] == 9000, "The Rare supply bucket must split equally among both grenades and the kit.");
		Check(counts[LootKind.Health] == 72000, "Health must receive 6/17 of all drops with a 25% flare pre-roll.");
		Check(counts[LootKind.Rifle] == 0 && counts[LootKind.Shotgun] == 0 && counts[LootKind.BaseballBat] == 0, "Supply crates must never drop weapons.");

		var boundary = Roll(
			flareChance: 0f,
			flareRoll: 0f,
			rarityRoll: 0f,
			itemRoll: 1f
		);
		Check(boundary.Id == LootKind.Health, "The only Common supply item must be health for every item roll.");
		var uncommonThreshold = 0.4f / (0.4f + 0.3f + 0.15f);
		var uncommonBoundary = Roll(
			flareChance: 0f,
			flareRoll: 0.5f,
			rarityRoll: uncommonThreshold,
			itemRoll: 0f
		);
		Check(uncommonBoundary.Id == LootKind.Armor, "The normalized Common boundary must start the Uncommon armor/dice bucket.");
		var lastCommonRoll = MathF.BitDecrement(uncommonThreshold);
		var lastHealthRoll = MathF.BitDecrement(0.5f);
		var belowUncommonBoundary = Roll(
			flareChance: 0f,
			flareRoll: 0.5f,
			rarityRoll: lastCommonRoll,
			itemRoll: lastHealthRoll
		);
		Check(condition: belowUncommonBoundary.Id == LootKind.Health, message: "The float immediately below the normalized Uncommon boundary must remain health.");
		var itemBoundary = Roll(
			flareChance: 0f,
			flareRoll: 0.5f,
			rarityRoll: uncommonThreshold,
			itemRoll: 0.5f
		);
		Check(condition: itemBoundary.Id == LootKind.RerollDice, message: "The exact Uncommon item midpoint must start dice.");
		var lastFlareRoll = MathF.BitDecrement(0.25f);
		var belowFlareBoundary = Roll(
			flareChance: 0.25f,
			flareRoll: lastFlareRoll,
			rarityRoll: 1f,
			itemRoll: 1f
		);
		Check(condition: belowFlareBoundary.Id == LootKind.Flare, message: "A successful contextual flare must retain priority over armor.");
		var flareBoundary = Roll(
			flareChance: 0.25f,
			flareRoll: 0.25f,
			rarityRoll: uncommonThreshold,
			itemRoll: 0f
		);
		Check(condition: flareBoundary.Id == LootKind.Armor, message: "The exact flare boundary must fall through to the tuned armor draw without a retry.");
		var finalBoundary = Roll(
			flareChance: 0f,
			flareRoll: 1f,
			rarityRoll: 1f,
			itemRoll: 1f
		);
		Check(finalBoundary.Id == LootKind.SentryKit, "Endpoint one must select the Rare sentry, never an empty higher rarity.");
		var noFlareCounts = Enum.GetValues<LootKind>().ToDictionary(kind => kind, _ => 0);
		for (var rarity = 0; rarity < 340; rarity++)
		{
			for (var common = 0; common < 6; common++)
			{
				var item = Roll(
					flareChance: 0f,
					flareRoll: 0.5f,
					rarityRoll: (rarity + 0.5f) / 340f,
					itemRoll: (common + 0.5f) / 6f
				);
				noFlareCounts[item.Id]++;
			}
		}
		Check(noFlareCounts[LootKind.Flare] == 0 && noFlareCounts[LootKind.Armor] == 360, "Empty Epic/Legendary tiers redistribute: armor receives 3/17 without flares.");
		Check(noFlareCounts[LootKind.Health] == 960 && noFlareCounts[LootKind.Rifle] == 0
			&& noFlareCounts[LootKind.Shotgun] == 0 && noFlareCounts[LootKind.RerollDice] == noFlareCounts[LootKind.Armor],
			"Health receives 8/17 while dice and armor each receive 3/17 without flares.");
		Check(noFlareCounts[LootKind.SentryKit] == 120 && noFlareCounts[LootKind.FragGrenade] == 120
			&& noFlareCounts[LootKind.StickyGrenade] == 120, "Each Rare supply receives 1/17 without flares.");
		for (var item = 0; item <= 100; item++)
		{
			var uncommon = Roll(
				flareChance: 0f,
				flareRoll: 0.5f,
				rarityRoll: 0.6f,
				itemRoll: item / 100f
			);
			Check(uncommon.Rarity == GameRarity.Uncommon, "Item draws must stay in the selected Uncommon bucket.");
			var expectedKind = item < 50 ? LootKind.Armor : LootKind.RerollDice;
			Check(uncommon.Id == expectedKind, "Uncommon must split evenly between armor and dice, including midpoint and endpoint.");
		}
	}

	internal static void WeaponDrops()
	{
		var counts = GameLootCatalog.All.ToDictionary(item => item.Id, _ => 0);
		for (var index = 0; index < 900; index++)
		{
			var roll = (index + 0.5f) / 900f;
			var item = GameLootCatalog.RollWeapon(random: () => roll);
			Check(condition: item.Effect == LootEffect.Weapon, message: "Weapon crates must exclude every consumable, including contextual flares.");
			counts[item.Id]++;
		}

		Check(condition: counts[LootKind.Rifle] == 300 && counts[LootKind.Shotgun] == 300 && counts[LootKind.BaseballBat] == 300, message: "Weapon crate drops must choose weapons equally.");
		Check(condition: counts[LootKind.DroppedWeapon] == 0, message: "Replacement-only weapons must never enter weapon crate rolls.");
		var first = GameLootCatalog.RollWeapon(random: () => 0f);
		var boundary = GameLootCatalog.RollWeapon(random: () => 0.5f);
		var last = GameLootCatalog.RollWeapon(random: () => 1f);
		Check(condition: first.Id == LootKind.Rifle, message: "Zero must choose the first weapon.");
		Check(condition: boundary.Id == LootKind.Shotgun && last.Id == LootKind.BaseballBat, message: "Weapon interval boundaries and endpoint one must be valid.");
		foreach (var invalidRoll in new[] { -0.1f, 1.1f, float.NaN, float.PositiveInfinity })
		{
			Reject(() => GameLootCatalog.RollWeapon(random: () => invalidRoll));
		}
	}

	internal static void Visuals()
	{
		foreach (var item in GameLootCatalog.All)
		{
			Check(item.VisualParts.Count > 0, "Every item needs visible geometry.");
			foreach (var part in item.VisualParts)
			{
				Check(!string.IsNullOrWhiteSpace(part.Name) && !string.IsNullOrWhiteSpace(part.ModelPath), "Visual parts need names and model paths.");
				Check(part.UsesModelSize || part.Size.x > 0f && part.Size.y > 0f && part.Size.z > 0f, "Visual dimensions must be positive.");
			}
		}

		foreach (var kind in new[] { LootKind.Health, LootKind.Armor, LootKind.Flare, LootKind.RerollDice, LootKind.SentryKit })
		{
			var parts = GameLootCatalog.Get(kind).VisualParts;
			Check(
				condition: parts.Count == 1 && parts[0].UsesModelSize && parts[0].ModelPath.StartsWith("models/loot/mod_pickup_"),
				message: $"{kind} must use its own model at its authored size."
			);
		}
		Check(GameLootCatalog.Get(LootKind.Rifle).VisualParts.Count == 4 && GameLootCatalog.Get(LootKind.Shotgun).VisualParts.Count == 4,
			"Weapon prototypes must retain their four parts.");
	}

	internal static void Invalid()
	{
		Reject(() => GameLootCatalog.Get((LootKind)999));
		foreach (var chance in new[] { -0.1f, 1.1f, float.NaN, float.PositiveInfinity })
		{
			Reject(() => GameLootCatalog.Roll(flareChance: chance, random: () => 0.5f));
		}
		foreach (var roll in new[] { -0.1f, 1.1f, float.NaN, float.PositiveInfinity })
		{
			Reject(() => GameLootCatalog.Roll(flareChance: 0f, random: () => roll));
			Reject(() => Roll(
				flareChance: 0f,
				flareRoll: 0.5f,
				rarityRoll: roll,
				itemRoll: 0.5f
			));
			Reject(() => Roll(
				flareChance: 0f,
				flareRoll: 0.5f,
				rarityRoll: 0.5f,
				itemRoll: roll
			));
		}
	}

	private static LootDefinition Roll(
		float flareChance,
		float flareRoll,
		float rarityRoll,
		float itemRoll
	)
	{
		var rolls = new[] { flareRoll, rarityRoll, itemRoll };
		var index = 0;
		return GameLootCatalog.Roll(flareChance: flareChance, random: () => rolls[index++]);
	}

	private static void Reject(Action action)
	{
		try
		{
			action();
		}
		catch (ArgumentOutOfRangeException)
		{
			return;
		}

		throw new InvalidOperationException("Invalid loot input must throw.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}

	private sealed class TestCollector : ILootCollector
	{
		public float Health { get; set; } = 100f;
		public float MaxHealth { get; set; } = 100f;
		public int Armor { get; set; }
		public int MaxArmor { get; set; } = 50;
		public int RerollDice { get; set; }
		public float HealthPickupMultiplier { get; set; } = 1f;
		public float ArmorPickupMultiplier { get; set; } = 1f;
		public bool IsRoundOver { get; set; }
		public bool HasDeadTeammate { get; set; }
		public bool HasSentryKit { get; set; }
		public bool AcceptActions { get; set; } = true;
		public int EffectCalls { get; private set; }
		public int FlaresFired { get; private set; }
		public float SurvivorHealth { get; set; } = 100f;
		public bool CanReceiveHealthPickup => Health < MaxHealth || SurvivorHealth < 100f;
		public float HealthPickupTotal => Health + SurvivorHealth;

		public bool RestoreHealthFromPickup(float amount)
		{
			var restored = RestoreHealth(amount);
			if (AcceptActions && SurvivorHealth < 100f)
			{
				SurvivorHealth = MathF.Min(100f, SurvivorHealth + amount);
				restored = true;
			}

			return restored;
		}

		public bool RestoreHealth(float amount)
		{
			EffectCalls++;
			if (!AcceptActions)
			{
				return false;
			}
			Health = MathF.Min(MaxHealth, Health + amount);
			return true;
		}

		public bool AddArmor(int amount)
		{
			EffectCalls++;
			if (!AcceptActions)
			{
				return false;
			}
			Armor += amount;
			return true;
		}

		public bool AddRerollDice(int amount)
		{
			EffectCalls++;
			if (!AcceptActions)
			{
				return false;
			}
			RerollDice += amount;
			return true;
		}

		public int GrenadeCount(GrenadeKind kind)
		{
			return 0;
		}

		public bool AddGrenades(GrenadeKind kind, int amount)
		{
			EffectCalls++;
			return AcceptActions;
		}

		public bool FireReviveFlare()
		{
			EffectCalls++;
			if (!AcceptActions)
			{
				return false;
			}
			FlaresFired++;
			return true;
		}

		public bool AddSentryKit()
		{
			EffectCalls++;
			if (!AcceptActions || HasSentryKit || IsRoundOver)
			{
				return false;
			}

			HasSentryKit = true;
			return true;
		}
	}
}

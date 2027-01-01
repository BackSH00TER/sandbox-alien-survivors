using System;
using System.Collections.Generic;
using System.Linq;

public enum LootKind
{
	Health = 0,
	Rifle = 1,
	Shotgun = 2,
	Flare = 3,
	Armor = 4,
	RerollDice = 5,
	BaseballBat = 6,
	FragGrenade = 7,
	StickyGrenade = 8,
	SentryKit = 9,
	DroppedWeapon = 10
}

public enum LootEffect
{
	Health,
	Weapon,
	ReviveFlare,
	Armor,
	RerollDice,
	Grenade,
	SentryKit
}

public interface ILootCollector
{
	float Health { get; }
	float MaxHealth { get; }
	int Armor { get; }
	int MaxArmor { get; }
	int RerollDice { get; }
	float HealthPickupMultiplier { get; }
	float ArmorPickupMultiplier { get; }
	bool IsRoundOver { get; }
	bool HasDeadTeammate { get; }
	bool RestoreHealth(float amount);
	bool AddArmor(int amount);
	bool AddRerollDice(int amount);
	bool FireReviveFlare();
	int GrenadeCount(GrenadeKind kind);
	bool AddGrenades(GrenadeKind kind, int amount);
	bool HasSentryKit { get; }
	bool AddSentryKit();
}

public enum LootWeaponSlot
{
	None,
	Rifle,
	Shotgun
}

public sealed class LootVisualPart
{
	public string Name { get; init; }
	public string ModelPath { get; init; } = "models/dev/box.vmdl";
	public Vector3 Position { get; init; }
	public Vector3 Size { get; init; }
	public Color Tint { get; init; }
	public bool ScaleToModelWidth { get; init; }
}

public sealed class LootDefinition
{
	public LootKind Id { get; init; }
	public string Name { get; init; }
	public LootEffect Effect { get; init; }
	public int Amount { get; init; }
	public bool CanBeMagnetAttracted { get; init; }
	public GameRarity? Rarity { get; init; }
	public Func<ILootCollector, int, bool> CanCollect { get; init; }
	public Func<ILootCollector, int, bool> Collect { get; init; }
	/// <summary>Text shown to the player who collects the item, after the amount gained. Weapons have their own prompt.</summary>
	public string PopupLabel { get; init; }
	public Color PopupColor { get; init; } = Color.White;
	/// <summary>How much of this item's effect the player has, so the popup shows what was really gained. Null if there is no amount.</summary>
	public Func<ILootCollector, float> GetHeld { get; init; }
	public string WeaponResourcePath { get; init; }
	public LootWeaponSlot WeaponSlot { get; init; }
	public IReadOnlyList<LootVisualPart> VisualParts { get; init; }
}

/// <summary>Shared loot data. After the contextual flare roll, choose a rarity bucket and then an equally likely item within it.</summary>
public static class GameLootCatalog
{
	public static IReadOnlyList<RarityBucket> Rarities { get; } = Array.AsReadOnly(new[]
	{
		new RarityBucket(id: GameRarity.Common, chance: 0.4f),
		new RarityBucket(id: GameRarity.Uncommon, chance: 0.3f),
		new RarityBucket(id: GameRarity.Rare, chance: 0.15f),
		new RarityBucket(id: GameRarity.Epic, chance: 0.1f),
		new RarityBucket(id: GameRarity.Legendary, chance: 0.05f)
	});

	// Rebuilt when code reloads. Carrying the callbacks over can attach them to the wrong items, such as dice giving armor.
	[field: Sandbox.SkipHotload]
	public static IReadOnlyList<LootDefinition> All { get; } = Array.AsReadOnly(new[]
	{
		new LootDefinition
		{
			Id = LootKind.Health,
			Name = "Health +50",
			Effect = LootEffect.Health,
			Amount = 50,
			CanBeMagnetAttracted = true,
			Rarity = GameRarity.Common,
			CanCollect = (collector, amount) => collector.Health < collector.MaxHealth,
			Collect = (collector, amount) =>
			{
				var healing = amount * collector.HealthPickupMultiplier;
				return collector.RestoreHealth(healing);
			},
			PopupLabel = "Health",
			PopupColor = new Color(
				r: 1f,
				g: 0.45f,
				b: 0.5f
			),
			GetHeld = collector => collector.Health,
			VisualParts = HealthParts()
		},
		new LootDefinition
		{
			Id = LootKind.Rifle,
			Name = "Rifle",
			Effect = LootEffect.Weapon,
			CanBeMagnetAttracted = false,
			Rarity = GameRarity.Common,
			WeaponResourcePath = "weapons/rifle.weapon",
			WeaponSlot = LootWeaponSlot.Rifle,
			VisualParts = RifleParts()
		},
		new LootDefinition
		{
			Id = LootKind.Shotgun,
			Name = "Shotgun",
			Effect = LootEffect.Weapon,
			CanBeMagnetAttracted = false,
			Rarity = GameRarity.Common,
			WeaponResourcePath = "weapons/shotgun.weapon",
			WeaponSlot = LootWeaponSlot.Shotgun,
			VisualParts = ShotgunParts()
		},
		new LootDefinition
		{
			Id = LootKind.Flare,
			Name = "Flare Gun",
			Effect = LootEffect.ReviveFlare,
			CanBeMagnetAttracted = true,
			CanCollect = (collector, amount) => collector.HasDeadTeammate,
			Collect = (collector, amount) => collector.FireReviveFlare(),
			PopupLabel = "Flare fired",
			PopupColor = new Color(
				r: 1f,
				g: 0.55f,
				b: 0.3f
			),
			VisualParts = FlareParts()
		},
		new LootDefinition
		{
			Id = LootKind.Armor,
			Name = "Armor +5",
			Effect = LootEffect.Armor,
			Amount = 5,
			CanBeMagnetAttracted = true,
			Rarity = GameRarity.Uncommon,
			CanCollect = (collector, amount) => collector.Armor < collector.MaxArmor,
			Collect = (collector, amount) =>
			{
				if (collector.Armor >= collector.MaxArmor)
				{
					return false;
				}

				// Like healing, a pickup only fills what is missing.
				var armor = Math.Min(ArmorPickupAmount(collector, amount), collector.MaxArmor - collector.Armor);
				return collector.AddArmor((int)armor);
			},
			PopupLabel = "Armor",
			PopupColor = new Color(
				r: 0.2f,
				g: 0.75f,
				b: 1f
			),
			GetHeld = collector => collector.Armor,
			VisualParts = ArmorParts()
		},
		new LootDefinition
		{
			Id = LootKind.RerollDice,
			Name = "Reroll Dice +1",
			Effect = LootEffect.RerollDice,
			Amount = 1,
			CanBeMagnetAttracted = true,
			Rarity = GameRarity.Uncommon,
			CanCollect = (collector, amount) => !collector.IsRoundOver && collector.RerollDice <= int.MaxValue - amount,
			Collect = (collector, amount) => collector.AddRerollDice(amount),
			PopupLabel = "Reroll",
			PopupColor = new Color(
				r: 0.84f,
				g: 0.71f,
				b: 1f
			),
			GetHeld = collector => collector.RerollDice,
			VisualParts = DiceParts()
		},
		new LootDefinition
		{
			Id = LootKind.BaseballBat,
			Name = "Baseball Bat",
			Effect = LootEffect.Weapon,
			CanBeMagnetAttracted = false,
			Rarity = GameRarity.Common,
			WeaponResourcePath = "weapons/bat.weapon",
			VisualParts = BatParts()
		},
		new LootDefinition
		{
			Id = LootKind.FragGrenade,
			Name = "Frag Grenade +2",
			Effect = LootEffect.Grenade,
			Amount = 2,
			CanBeMagnetAttracted = true,
			Rarity = GameRarity.Rare,
			CanCollect = (collector, amount) => CanCollectGrenade(collector: collector, kind: GrenadeKind.Frag),
			Collect = (collector, amount) => collector.AddGrenades(kind: GrenadeKind.Frag, amount: amount),
			PopupLabel = "Frag",
			PopupColor = new Color(
				r: 1f,
				g: 0.75f,
				b: 0.3f
			),
			GetHeld = collector => collector.GrenadeCount(GrenadeKind.Frag),
			VisualParts = GrenadeParts(GrenadeKind.Frag)
		},
		new LootDefinition
		{
			Id = LootKind.StickyGrenade,
			Name = "Sticky Grenade +2",
			Effect = LootEffect.Grenade,
			Amount = 2,
			CanBeMagnetAttracted = true,
			Rarity = GameRarity.Rare,
			CanCollect = (collector, amount) => CanCollectGrenade(collector: collector, kind: GrenadeKind.Sticky),
			Collect = (collector, amount) => collector.AddGrenades(kind: GrenadeKind.Sticky, amount: amount),
			PopupLabel = "Sticky",
			PopupColor = new Color(
				r: 0.5f,
				g: 0.95f,
				b: 0.6f
			),
			GetHeld = collector => collector.GrenadeCount(GrenadeKind.Sticky),
			VisualParts = GrenadeParts(GrenadeKind.Sticky)
		},
		new LootDefinition
		{
			Id = LootKind.SentryKit,
			Name = "Sentry Kit",
			Effect = LootEffect.SentryKit,
			Amount = 1,
			CanBeMagnetAttracted = true,
			Rarity = GameRarity.Rare,
			CanCollect = (collector, amount) => !collector.IsRoundOver && !collector.HasSentryKit,
			Collect = (collector, amount) => collector.AddSentryKit(),
			PopupLabel = "Sentry",
			PopupColor = Color.Cyan,
			GetHeld = collector => collector.HasSentryKit ? 1f : 0f,
			VisualParts = new[]
			{
				new LootVisualPart
				{
					Name = "Sentry Base",
					Size = new Vector3(
						x: 28f,
						y: 28f,
						z: 8f
					),
					Tint = Color.Gray
				},
				new LootVisualPart
				{
					Name = "Sentry Head",
					Position = Vector3.Up * 12f,
					Size = new Vector3(
						x: 24f,
						y: 16f,
						z: 16f
					),
					Tint = Color.Cyan
				}
			}
		},
		new LootDefinition
		{
			Id = LootKind.DroppedWeapon,
			Name = "Dropped Weapon",
			Effect = LootEffect.Weapon,
			WeaponResourcePath = "weapons/pistol.weapon",
			VisualParts = new[]
			{
				new LootVisualPart
				{
					Name = "Pistol Barrel",
					Size = new Vector3(
						x: 22f,
						y: 5f,
						z: 6f
					),
					Tint = Color.Gray
				},
				new LootVisualPart
				{
					Name = "Pistol Grip",
					Position = new Vector3(
						x: -6f,
						y: 0f,
						z: -6f
					),
					Size = new Vector3(
						x: 6f,
						y: 5f,
						z: 10f
					),
					Tint = Color.Black
				}
			}
		}
	});

	[Sandbox.SkipHotload] private static readonly IReadOnlyDictionary<LootKind, LootDefinition> ById = All.ToDictionary(item => item.Id);
	[Sandbox.SkipHotload]
	private static readonly IReadOnlyDictionary<GameRarity, LootDefinition[]> RarityDrops = Rarities.ToDictionary(
		keySelector: rarity => rarity.Id,
		elementSelector: rarity => All.Where(item => item.Rarity == rarity.Id && item.Effect != LootEffect.Weapon).ToArray()
	);
	[Sandbox.SkipHotload] private static readonly LootDefinition[] WeaponDrops = All.Where(item => item.Effect == LootEffect.Weapon && item.Rarity.HasValue).ToArray();

	static GameLootCatalog()
	{
		foreach (var item in All)
		{
			if (string.IsNullOrWhiteSpace(item.Name) || !Enum.IsDefined(item.Effect)
				|| item.VisualParts == null || item.VisualParts.Count == 0)
			{
				throw new InvalidOperationException($"Loot '{item.Id}' needs a name, valid effect and visual parts.");
			}
			if (item.Effect is LootEffect.Health or LootEffect.Armor or LootEffect.RerollDice or LootEffect.Grenade && item.Amount <= 0)
			{
				throw new InvalidOperationException($"Loot '{item.Id}' needs a positive effect amount.");
			}
			if (item.Effect == LootEffect.Weapon && string.IsNullOrWhiteSpace(item.WeaponResourcePath))
			{
				throw new InvalidOperationException($"Loot '{item.Id}' needs a weapon resource path.");
			}
			if (item.Effect != LootEffect.Weapon && (item.CanCollect == null || item.Collect == null))
			{
				throw new InvalidOperationException($"Loot '{item.Id}' needs eligibility and collection callbacks.");
			}
			if (item.Effect != LootEffect.Weapon && string.IsNullOrWhiteSpace(item.PopupLabel))
			{
				throw new InvalidOperationException($"Loot '{item.Id}' needs a popup label.");
			}
			if (item.Id is not LootKind.Flare and not LootKind.DroppedWeapon && (!item.Rarity.HasValue || !RarityDrops.ContainsKey(item.Rarity.Value)))
			{
				throw new InvalidOperationException($"Loot '{item.Id}' needs a configured rarity bucket.");
			}
			if (item.Id is LootKind.Flare or LootKind.DroppedWeapon && item.Rarity.HasValue)
			{
				throw new InvalidOperationException($"Contextual loot '{item.Id}' must not also belong to a rarity bucket.");
			}
		}
		var hasSupplyDrops = Rarities.Any(rarity => rarity.Chance > 0f && RarityDrops[rarity.Id].Length > 0);
		if (!hasSupplyDrops)
		{
			throw new InvalidOperationException("Loot needs at least one populated positive-chance supply rarity.");
		}
		var totalChance = Rarities.Sum(rarity => rarity.Chance);
		if (MathF.Abs(totalChance - 1f) > 0.0001f)
		{
			throw new InvalidOperationException("Loot rarity chances must total 100%.");
		}
	}

	public static LootDefinition Get(LootKind kind)
	{
		if (!ById.TryGetValue(kind, out var definition))
		{
			throw new ArgumentOutOfRangeException(nameof(kind), "Loot kind must have a catalog definition.");
		}

		return definition;
	}

	private static bool CanCollectGrenade(ILootCollector collector, GrenadeKind kind)
	{
		var maximum = GameGrenadeCatalog.Get(kind).MaxCarried;
		return !collector.IsRoundOver && collector.GrenadeCount(kind) < maximum;
	}

	/// <summary>For example "+5 Armor", or only the label for items without an amount.</summary>
	public static string PopupText(LootDefinition definition, float gained)
	{
		if (definition.GetHeld == null)
		{
			return definition.PopupLabel;
		}

		// A sliver of healing still counts as something gained.
		var amount = Math.Max(1, (int)MathF.Round(gained));
		return $"+{amount} {definition.PopupLabel}";
	}

	public static double ArmorPickupAmount(ILootCollector collector, int amount)
	{
		return Math.Ceiling(amount * (double)collector.ArmorPickupMultiplier);
	}

	public static LootDefinition Roll(float flareChance, Func<float> random)
	{
		if (!float.IsFinite(flareChance) || flareChance < 0f || flareChance > 1f)
		{
			throw new ArgumentOutOfRangeException(nameof(flareChance), "Flare chance must be between zero and one.");
		}

		if (NextRoll(random) < flareChance)
		{
			return Get(LootKind.Flare);
		}

		var rarities = Rarities.Where(rarity => rarity.Chance > 0f && RarityDrops[rarity.Id].Length > 0).ToArray();
		return RarityDraw.Pick(
			buckets: rarities,
			getCandidates: rarity => RarityDrops[rarity],
			random: () => NextRoll(random)
		);
	}

	public static LootDefinition RollWeapon(Func<float> random)
	{
		var roll = NextRoll(random);
		var index = Math.Min((int)(roll * WeaponDrops.Length), WeaponDrops.Length - 1);
		return WeaponDrops[index];
	}

	private static float NextRoll(Func<float> random)
	{
		ArgumentNullException.ThrowIfNull(random);
		var roll = random();
		if (!float.IsFinite(roll) || roll < 0f || roll > 1f)
		{
			throw new ArgumentOutOfRangeException(nameof(random), "Loot rolls must be between zero and one.");
		}

		return roll;
	}

	private static IReadOnlyList<LootVisualPart> HealthParts()
	{
		return Array.AsReadOnly(new[]
		{
			new LootVisualPart
			{
				Name = "Medkit",
				Size = new Vector3(
					x: 18f,
					y: 24f,
					z: 12f
				),
				Tint = new Color(
					r: 0.9f,
					g: 0.15f,
					b: 0.2f
				)
			},
			new LootVisualPart
			{
				Name = "Cross Vertical",
				Position = Vector3.Up * 7f,
				Size = new Vector3(
					x: 5f,
					y: 16f,
					z: 2f
				),
				Tint = Color.White
			},
			new LootVisualPart
			{
				Name = "Cross Horizontal",
				Position = Vector3.Up * 7f,
				Size = new Vector3(
					x: 13f,
					y: 5f,
					z: 2f
				),
				Tint = Color.White
			}
		});
	}

	private static IReadOnlyList<LootVisualPart> RifleParts()
	{
		return WeaponParts(
			red: 0.25f,
			green: 0.65f,
			blue: 1f
		);
	}

	private static IReadOnlyList<LootVisualPart> ShotgunParts()
	{
		return WeaponParts(
			red: 1f,
			green: 0.65f,
			blue: 0.15f
		);
	}

	private static IReadOnlyList<LootVisualPart> BatParts()
	{
		return Array.AsReadOnly(new[]
		{
			new LootVisualPart
			{
				Name = "Bat",
				ModelPath = "models/weapons/mod_weapon_bat.vmdl",
				Position = Vector3.Backward * 20f,
				Size = Vector3.One * 48f,
				Tint = Color.White,
				ScaleToModelWidth = true
			}
		});
	}

	private static IReadOnlyList<LootVisualPart> WeaponParts(
		float red,
		float green,
		float blue
	)
	{
		var tint = new Color(
			r: red,
			g: green,
			b: blue
		);
		return Array.AsReadOnly(new[]
		{
			new LootVisualPart
			{
				Name = "Receiver",
				Size = new Vector3(
					x: 26f,
					y: 5f,
					z: 6f
				),
				Tint = tint
			},
			new LootVisualPart
			{
				Name = "Barrel",
				Position = Vector3.Forward * 20f,
				Size = new Vector3(
					x: 16f,
					y: 3f,
					z: 3f
				),
				Tint = new Color(
					r: 0.2f,
					g: 0.23f,
					b: 0.26f
				)
			},
			new LootVisualPart
			{
				Name = "Stock",
				Position = Vector3.Backward * 18f + Vector3.Down * 2f,
				Size = new Vector3(
					x: 12f,
					y: 6f,
					z: 9f
				),
				Tint = tint
			},
			new LootVisualPart
			{
				Name = "Grip",
				Position = Vector3.Backward * 4f + Vector3.Down * 7f,
				Size = new Vector3(
					x: 5f,
					y: 4f,
					z: 10f
				),
				Tint = tint
			}
		});
	}

	private static IReadOnlyList<LootVisualPart> ArmorParts()
	{
		var tint = new Color(
			r: 0.2f,
			g: 0.75f,
			b: 1f
		);
		return Array.AsReadOnly(new[]
		{
			new LootVisualPart
			{
				Name = "Armor Plate",
				Size = new Vector3(
					x: 8f,
					y: 22f,
					z: 26f
				),
				Tint = tint
			},
			new LootVisualPart
			{
				Name = "Armor Base",
				Position = Vector3.Down * 16f,
				Size = new Vector3(
					x: 8f,
					y: 14f,
					z: 8f
				),
				Tint = tint
			},
			new LootVisualPart
			{
				Name = "Armor Stripe",
				Position = Vector3.Forward * 5f,
				Size = new Vector3(
					x: 2f,
					y: 4f,
					z: 20f
				),
				Tint = Color.White
			}
		});
	}

	private static IReadOnlyList<LootVisualPart> FlareParts()
	{
		var tint = new Color(
			r: 1f,
			g: 0.25f,
			b: 0.15f
		);
		return Array.AsReadOnly(new[]
		{
			new LootVisualPart
			{
				Name = "Flare Body",
				Size = new Vector3(
					x: 20f,
					y: 7f,
					z: 8f
				),
				Tint = tint
			},
			new LootVisualPart
			{
				Name = "Flare Barrel",
				Position = Vector3.Forward * 14f,
				Size = new Vector3(
					x: 12f,
					y: 8f,
					z: 8f
				),
				Tint = new Color(
					r: 0.2f,
					g: 0.23f,
					b: 0.26f
				)
			},
			new LootVisualPart
			{
				Name = "Flare Grip",
				Position = Vector3.Backward * 6f + Vector3.Down * 8f,
				Size = new Vector3(
					x: 5f,
					y: 5f,
					z: 10f
				),
				Tint = tint
			}
		});
	}

	private static IReadOnlyList<LootVisualPart> DiceParts()
	{
		var parts = new List<LootVisualPart>
		{
			new LootVisualPart
			{
				Name = "Die",
				Size = Vector3.One * 22f,
				Tint = new Color(
					r: 0.95f,
					g: 0.9f,
					b: 0.75f
				)
			}
		};
		// Opposite faces add to seven. Raised dark pips remain readable as the pickup rotates.
		AddDiceFace(
			parts: parts,
			normal: Vector3.Up,
			horizontal: Vector3.Forward,
			vertical: Vector3.Left,
			value: 1
		);
		AddDiceFace(
			parts: parts,
			normal: Vector3.Down,
			horizontal: Vector3.Forward,
			vertical: Vector3.Left,
			value: 6
		);
		AddDiceFace(
			parts: parts,
			normal: Vector3.Forward,
			horizontal: Vector3.Left,
			vertical: Vector3.Up,
			value: 2
		);
		AddDiceFace(
			parts: parts,
			normal: Vector3.Backward,
			horizontal: Vector3.Left,
			vertical: Vector3.Up,
			value: 5
		);
		AddDiceFace(
			parts: parts,
			normal: Vector3.Left,
			horizontal: Vector3.Forward,
			vertical: Vector3.Up,
			value: 3
		);
		AddDiceFace(
			parts: parts,
			normal: Vector3.Right,
			horizontal: Vector3.Forward,
			vertical: Vector3.Up,
			value: 4
		);
		return parts.AsReadOnly();
	}

	private static IReadOnlyList<LootVisualPart> GrenadeParts(GrenadeKind kind)
	{
		return Array.AsReadOnly(new[]
		{
			new LootVisualPart
			{
				Name = "Grenade",
				ModelPath = GameGrenadeCatalog.Get(kind).ModelPath,
				Size = Vector3.One * 20f,
				Tint = Color.White,
				ScaleToModelWidth = true
			}
		});
	}

	private static void AddDiceFace(
		List<LootVisualPart> parts,
		Vector3 normal,
		Vector3 horizontal,
		Vector3 vertical,
		int value
	)
	{
		var positions = new List<Vector2>();
		if (value % 2 == 1)
		{
			positions.Add(Vector2.Zero);
		}
		if (value >= 2)
		{
			positions.Add(new Vector2(-1f, -1f));
			positions.Add(new Vector2(1f, 1f));
		}
		if (value >= 4)
		{
			positions.Add(new Vector2(-1f, 1f));
			positions.Add(new Vector2(1f, -1f));
		}
		if (value == 6)
		{
			positions.Add(new Vector2(-1f, 0f));
			positions.Add(new Vector2(1f, 0f));
		}
		foreach (var position in positions)
		{
			var pip = new LootVisualPart
			{
				Name = "Die Pip",
				ModelPath = "models/dev/sphere.vmdl",
				Position = normal * 11f + horizontal * (position.x * 5.5f) + vertical * (position.y * 5.5f),
				Size = Vector3.One * 3.5f,
				Tint = new Color(
					r: 0.08f,
					g: 0.06f,
					b: 0.12f
				),
				ScaleToModelWidth = true
			};
			parts.Add(pip);
		}
	}
}

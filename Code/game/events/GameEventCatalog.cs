using System;
using System.Collections.Generic;
using System.Linq;

public enum GameEventKind
{
	// Quiet is an explicit outcome, not a missing event or an empty rarity.
	None = 0,
	Dropship = 1,
	WeaponAirdrop = 2,
	Boss = 3,
	ThickFog = 4,
	Rain = 5,
	Wind = 6,
	Snow = 7,
	Overcast = 8,
	RescueSurvivor = 9
}

public enum GameEventCategory
{
	Gameplay,
	Weather
}

public interface IGameEventWorld
{
	bool TryStartEvent(GameEventKind kind);
}

public sealed class GameEventDefinition
{
	public GameEventKind Id { get; init; }
	public string Label { get; init; }
	public string Icon { get; init; }
	public GameRarity Rarity { get; init; }
	public bool IsWeather { get; init; }
	public bool RandomEligible { get; init; } = true;
	public string ArrivalMoment { get; init; }

	/// <summary>How the round history describes this event starting.</summary>
	public string ArrivalLabel => ArrivalMoment ?? $"{Label} arrived";

	public Func<IGameEventWorld, bool> TryStart { get; init; }
}

public readonly record struct GameScheduledEvent(
	GameEventKind Kind,
	float Seconds,
	bool Occurred = false,
	bool IsFixed = false
);

/// <summary>World-event definitions. Timing and rarity weights belong to schedule slots, not event types.</summary>
public static class GameEventCatalog
{
	// Hotload must rebuild definitions and both indexes together when event types change.
	[field: Sandbox.SkipHotload]
	public static IReadOnlyList<GameEventDefinition> AllEvents { get; } = Array.AsReadOnly(new[]
	{
		new GameEventDefinition
		{
			Id = GameEventKind.None,
			Label = "Quiet interval",
			Icon = "hourglass_empty",
			Rarity = GameRarity.Common,
			TryStart = _ => true
		},
		new GameEventDefinition
		{
			Id = GameEventKind.Dropship,
			Label = "Alien dropship",
			Icon = "flight_land",
			Rarity = GameRarity.Rare,
			TryStart = world => world.TryStartEvent(GameEventKind.Dropship)
		},
		new GameEventDefinition
		{
			Id = GameEventKind.WeaponAirdrop,
			Label = "Weapon airdrop",
			Icon = "flight",
			Rarity = GameRarity.Uncommon,
			TryStart = world => world.TryStartEvent(GameEventKind.WeaponAirdrop)
		},
		new GameEventDefinition
		{
			Id = GameEventKind.Boss,
			Label = "Boss spawn",
			Icon = "star",
			Rarity = GameRarity.Legendary,
			RandomEligible = false,
			ArrivalMoment = "Boss spawned",
			TryStart = world => world.TryStartEvent(GameEventKind.Boss)
		},
		new GameEventDefinition
		{
			Id = GameEventKind.ThickFog,
			IsWeather = true,
			Label = "Thick fog",
			Icon = "foggy",
			Rarity = GameRarity.Common,
			ArrivalMoment = "Thick fog rolled in",
			TryStart = world => world.TryStartEvent(GameEventKind.ThickFog)
		},
		new GameEventDefinition
		{
			Id = GameEventKind.Rain,
			IsWeather = true,
			Label = "Rain",
			Icon = "rainy",
			Rarity = GameRarity.Common,
			ArrivalMoment = "Rain rolled in",
			TryStart = world => world.TryStartEvent(GameEventKind.Rain)
		},
		new GameEventDefinition
		{
			Id = GameEventKind.Wind,
			IsWeather = true,
			Label = "Wind",
			Icon = "air",
			Rarity = GameRarity.Common,
			ArrivalMoment = "Wind picked up",
			TryStart = world => world.TryStartEvent(GameEventKind.Wind)
		},
		new GameEventDefinition
		{
			Id = GameEventKind.Snow,
			IsWeather = true,
			Label = "Snow",
			Icon = "ac_unit",
			Rarity = GameRarity.Common,
			ArrivalMoment = "Snow began falling",
			TryStart = world => world.TryStartEvent(GameEventKind.Snow)
		},
		new GameEventDefinition
		{
			Id = GameEventKind.Overcast,
			IsWeather = true,
			Label = "Overcast",
			Icon = "cloud",
			Rarity = GameRarity.Common,
			ArrivalMoment = "Clouds rolled in",
			TryStart = world => world.TryStartEvent(GameEventKind.Overcast)
		},
		new GameEventDefinition
		{
			Id = GameEventKind.RescueSurvivor,
			Label = "Rescue survivor",
			Icon = "person_add",
			Rarity = GameRarity.Rare,
			ArrivalMoment = "Survivor needs rescue",
			TryStart = world => world.TryStartEvent(GameEventKind.RescueSurvivor)
		}
	});

	[Sandbox.SkipHotload] private static readonly IReadOnlyDictionary<GameEventKind, GameEventDefinition> ById = AllEvents.ToDictionary(item => item.Id);
	[Sandbox.SkipHotload]
	private static readonly IReadOnlyDictionary<GameEventCategory, Dictionary<GameRarity, GameEventDefinition[]>> RarityEvents = Enum.GetValues<GameEventCategory>()
		.ToDictionary(
			keySelector: category => category,
			elementSelector: category => AllEvents
				.Where(item => item.RandomEligible && (item.IsWeather == (category == GameEventCategory.Weather) || item.Id == GameEventKind.None))
				.GroupBy(item => item.Rarity)
				.ToDictionary(
					keySelector: group => group.Key,
					elementSelector: group => group.ToArray()
				)
		);

	static GameEventCatalog()
	{
		foreach (var item in AllEvents)
		{
			if (!Enum.IsDefined(item.Id) || string.IsNullOrWhiteSpace(item.Label)
				|| string.IsNullOrWhiteSpace(item.Icon) || item.TryStart == null
				|| !Enum.IsDefined(item.Rarity))
			{
				throw new InvalidOperationException($"Event '{item.Id}' needs valid metadata, rarity and a start callback.");
			}
		}
	}

	public static GameEventDefinition Get(GameEventKind kind)
	{
		if (!ById.TryGetValue(kind, out var definition))
		{
			throw new ArgumentOutOfRangeException(nameof(kind), "Event kind must have a catalog definition.");
		}

		return definition;
	}

	public static GameEventDefinition Roll(
		IReadOnlyList<RarityBucket> rarities,
		Func<float> random,
		GameEventCategory category = GameEventCategory.Gameplay
	)
	{
		ArgumentNullException.ThrowIfNull(random);
		var eligible = EligibleRarities(rarities: rarities, category: category);
		return RarityDraw.Pick(
			buckets: eligible,
			getCandidates: rarity => RarityEvents[category][rarity],
			random: random
		);
	}

	internal static RarityBucket[] EligibleRarities(
		IReadOnlyList<RarityBucket> rarities,
		GameEventCategory category = GameEventCategory.Gameplay
	)
	{
		ArgumentNullException.ThrowIfNull(rarities);
		if (!Enum.IsDefined(category))
		{
			throw new ArgumentOutOfRangeException(nameof(category));
		}
		if (rarities.Any(bucket => bucket == null)
			|| rarities.Select(bucket => bucket.Id).Distinct().Count() != rarities.Count)
		{
			throw new ArgumentException("Event slots require non-null, distinct rarity buckets.", nameof(rarities));
		}

		// Removing unpopulated buckets redistributes their weight without rerolling.
		var eligible = rarities.Where(bucket => bucket.Chance > 0f && RarityEvents[category].ContainsKey(bucket.Id)).ToArray();
		if (eligible.Length == 0)
		{
			throw new ArgumentException("Event slots need a positive weight for at least one populated rarity.", nameof(rarities));
		}

		return eligible;
	}
}

public sealed class GameEventSlot
{
	public float FirstRollSeconds { get; init; }
	public float MinimumDelaySeconds { get; init; }
	public float MaximumDelaySeconds { get; init; }
	/// <summary>Zero makes this a one-shot slot unless RepeatAfterDelay is enabled.</summary>
	public float RepeatIntervalSeconds { get; init; }
	/// <summary>Use each sampled delay for the next roll, including quiet or reserved outcomes.</summary>
	public bool RepeatAfterDelay { get; init; }
	public IReadOnlyList<RarityBucket> Rarities { get; init; }
}

/// <summary>A guaranteed one-shot arrival with an inclusive reservation against random starts.</summary>
public sealed class GameFixedEvent
{
	public GameEventKind Kind { get; init; }
	/// <summary>Total elapsed round seconds at which this event is due to start.</summary>
	public float StartAtSeconds { get; init; }
	public float PaddingBeforeSeconds { get; init; }
	public float PaddingAfterSeconds { get; init; }

	public bool Contains(float seconds)
	{
		return seconds >= StartAtSeconds - PaddingBeforeSeconds && seconds <= StartAtSeconds + PaddingAfterSeconds;
	}
}

/// <summary>Host-clock scheduling, independent of frame rate and of whether earlier ships are still alive.</summary>
public sealed class GameEventSchedule
{
	public const float MinimumIntervalSeconds = 90f;
	public const float MaximumIntervalSeconds = 180f;
	public static IReadOnlyList<GameFixedEvent> DefaultFixedEvents
	{
		get
		{
			return Array.AsReadOnly(new[]
			{
				new GameFixedEvent
				{
					Kind = GameEventKind.Boss,
					StartAtSeconds = 300f,
					PaddingBeforeSeconds = 30f,
					PaddingAfterSeconds = 30f
				}
			});
		}
	}

	// Hotload preserves cached static values, so build configuration from current code for each round.
	public static IReadOnlyList<GameEventSlot> DefaultSlots
	{
		get
		{
			return Array.AsReadOnly(new[]
			{
				new GameEventSlot
				{
					FirstRollSeconds = 0f,
					MinimumDelaySeconds = MinimumIntervalSeconds,
					MaximumDelaySeconds = MaximumIntervalSeconds,
					RepeatAfterDelay = true,
					Rarities = Array.AsReadOnly(new[]
					{
						new RarityBucket(id: GameRarity.Common, chance: 0.575f),
						new RarityBucket(id: GameRarity.Uncommon, chance: 0.3f),
						new RarityBucket(id: GameRarity.Rare, chance: 0.125f)
					})
				}
			});
		}
	}

	public static IReadOnlyList<GameEventSlot> DefaultWeatherSlots
	{
		get
		{
			return Array.AsReadOnly(new[]
			{
				new GameEventSlot
				{
					FirstRollSeconds = 0f,
					MinimumDelaySeconds = MinimumIntervalSeconds,
					MaximumDelaySeconds = MaximumIntervalSeconds,
					RepeatAfterDelay = true,
					Rarities = Array.AsReadOnly(new[]
					{
						new RarityBucket(id: GameRarity.Common, chance: 1f)
					})
				}
			});
		}
	}

	private sealed class SlotState
	{
		public GameEventSlot Definition { get; init; }
		public RarityBucket[] Rarities { get; init; }
		public float NextRollSeconds { get; set; }
	}

	private readonly List<SlotState> _slots = new();
	private readonly List<GameFixedEvent> _fixedEvents = new();
	private bool _fixedEventsScheduled;
	public GameEventCategory Category { get; }
	public float NextRollSeconds => _slots.Count == 0 ? float.PositiveInfinity : _slots.Min(slot => slot.NextRollSeconds);
	public IReadOnlyList<float> SlotRollSeconds => _slots.Select(slot => slot.NextRollSeconds).ToArray();

	public GameEventSchedule(
		IReadOnlyList<GameEventSlot> slots = null,
		IReadOnlyList<GameFixedEvent> fixedEvents = null,
		GameEventCategory category = GameEventCategory.Gameplay
	)
	{
		if (!Enum.IsDefined(category))
		{
			throw new ArgumentOutOfRangeException(nameof(category));
		}
		Category = category;
		var categoryFixedEvents = DefaultFixedEvents.Where(item => GameEventCatalog.Get(item.Kind).IsWeather == (category == GameEventCategory.Weather));
		foreach (var fixedEvent in fixedEvents ?? categoryFixedEvents.ToArray())
		{
			if (fixedEvent == null || !Enum.IsDefined(fixedEvent.Kind) || fixedEvent.Kind == GameEventKind.None
				|| GameEventCatalog.Get(fixedEvent.Kind).IsWeather != (category == GameEventCategory.Weather)
				|| !float.IsFinite(fixedEvent.StartAtSeconds) || fixedEvent.StartAtSeconds < 0f
				|| !float.IsFinite(fixedEvent.PaddingBeforeSeconds) || fixedEvent.PaddingBeforeSeconds < 0f
				|| !float.IsFinite(fixedEvent.PaddingAfterSeconds) || fixedEvent.PaddingAfterSeconds < 0f
				|| !float.IsFinite(fixedEvent.StartAtSeconds + fixedEvent.PaddingAfterSeconds))
			{
				throw new ArgumentException("Fixed events require an executable kind and finite non-negative times and padding.", nameof(fixedEvents));
			}

			var start = fixedEvent.StartAtSeconds - fixedEvent.PaddingBeforeSeconds;
			var end = fixedEvent.StartAtSeconds + fixedEvent.PaddingAfterSeconds;
			if (_fixedEvents.Any(existing => start <= existing.StartAtSeconds + existing.PaddingAfterSeconds
				&& end >= existing.StartAtSeconds - existing.PaddingBeforeSeconds))
			{
				throw new ArgumentException("Fixed event reservations must not overlap, including their boundaries.", nameof(fixedEvents));
			}

			_fixedEvents.Add(fixedEvent);
		}

		var categorySlots = category == GameEventCategory.Weather ? DefaultWeatherSlots : DefaultSlots;
		foreach (var slot in slots ?? categorySlots)
		{
			if (slot == null || !float.IsFinite(slot.FirstRollSeconds) || slot.FirstRollSeconds < 0f
				|| !float.IsFinite(slot.MinimumDelaySeconds) || slot.MinimumDelaySeconds < 0f
				|| !float.IsFinite(slot.MaximumDelaySeconds) || slot.MaximumDelaySeconds < slot.MinimumDelaySeconds
				|| !float.IsFinite(slot.RepeatIntervalSeconds) || slot.RepeatIntervalSeconds < 0f
				|| !float.IsFinite(slot.FirstRollSeconds + slot.MaximumDelaySeconds)
				|| (slot.RepeatIntervalSeconds > 0f && slot.FirstRollSeconds + slot.RepeatIntervalSeconds <= slot.FirstRollSeconds))
			{
				throw new ArgumentException("Event slots require finite non-negative times, maximum delay >= minimum delay, and a repeat interval that advances the clock.", nameof(slots));
			}

			if (slot.RepeatAfterDelay && (slot.RepeatIntervalSeconds != 0f
				|| slot.FirstRollSeconds + slot.MinimumDelaySeconds <= slot.FirstRollSeconds))
			{
				throw new ArgumentException("Delay-based repeating slots require a positive minimum delay that advances the clock and no fixed repeat interval.", nameof(slots));
			}

			// Active rounds retain a snapshot even when callers edit their configuration lists.
			var rarities = GameEventCatalog.EligibleRarities(rarities: slot.Rarities, category: category);
			_slots.Add(new SlotState
			{
				Definition = slot,
				Rarities = rarities,
				NextRollSeconds = slot.FirstRollSeconds
			});
		}
	}

	/// <summary>Continue another host's schedule. Its fixed events and consumed rolls are not repeated.</summary>
	public void Resume(IReadOnlyList<float> slotRollSeconds)
	{
		ArgumentNullException.ThrowIfNull(slotRollSeconds);
		if (slotRollSeconds.Count != _slots.Count || slotRollSeconds.Any(seconds => float.IsNaN(seconds) || seconds < 0f))
		{
			throw new ArgumentException("Resuming requires one non-negative roll time per slot.", nameof(slotRollSeconds));
		}

		for (var i = 0; i < _slots.Count; i++)
		{
			_slots[i].NextRollSeconds = slotRollSeconds[i];
		}

		_fixedEventsScheduled = true;
	}

	public IReadOnlyList<GameScheduledEvent> Advance(float elapsedSeconds, Func<float> random)
	{
		if (!float.IsFinite(elapsedSeconds) || elapsedSeconds < 0f)
		{
			throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
		}
		ArgumentNullException.ThrowIfNull(random);

		var scheduled = new List<GameScheduledEvent>();
		if (!_fixedEventsScheduled)
		{
			foreach (var fixedEvent in _fixedEvents)
			{
				scheduled.Add(new GameScheduledEvent(
					Kind: fixedEvent.Kind,
					Seconds: fixedEvent.StartAtSeconds,
					Occurred: false,
					IsFixed: true
				));
			}
			_fixedEventsScheduled = true;
		}

		if (elapsedSeconds < NextRollSeconds)
		{
			return scheduled;
		}

		while (true)
		{
			// Interleave overdue slots by due time; configuration order breaks ties.
			SlotState next = null;
			foreach (var slot in _slots)
			{
				if (slot.NextRollSeconds <= elapsedSeconds
					&& (next == null || slot.NextRollSeconds < next.NextRollSeconds))
				{
					next = slot;
				}
			}
			if (next == null)
			{
				break;
			}

			var definition = GameEventCatalog.Roll(
				rarities: next.Rarities,
				random: random,
				category: Category
			);
			var seconds = next.NextRollSeconds;
			if (definition.Id != GameEventKind.None || next.Definition.RepeatAfterDelay)
			{
				seconds = RollTime(
					start: next.NextRollSeconds + next.Definition.MinimumDelaySeconds,
					duration: next.Definition.MaximumDelaySeconds - next.Definition.MinimumDelaySeconds,
					random: random
				);
			}

			if (definition.Id != GameEventKind.None && !IsReserved(seconds))
			{
				scheduled.Add(new GameScheduledEvent(definition.Id, seconds));
			}

			if (next.Definition.RepeatAfterDelay)
			{
				next.NextRollSeconds = seconds;
			}
			else
			{
				next.NextRollSeconds = next.Definition.RepeatIntervalSeconds > 0f
					? next.NextRollSeconds + next.Definition.RepeatIntervalSeconds
					: float.PositiveInfinity;
			}
		}

		return scheduled;
	}

	public bool IsReserved(float seconds)
	{
		if (!float.IsFinite(seconds) || seconds < 0f)
		{
			throw new ArgumentOutOfRangeException(nameof(seconds));
		}

		return _fixedEvents.Any(fixedEvent => fixedEvent.Contains(seconds));
	}

	private static float RollTime(
		float start,
		float duration,
		Func<float> random
	)
	{
		var roll = random();
		if (!float.IsFinite(roll) || roll < 0f || roll > 1f)
		{
			throw new ArgumentOutOfRangeException(nameof(random), "Event time rolls must be between zero and one.");
		}

		return start + duration * roll;
	}
}

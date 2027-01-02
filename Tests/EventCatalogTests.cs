using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

internal static class EventCatalogTests
{
	internal static void Catalog()
	{
		var ids = GameEventCatalog.AllEvents.Select(item => item.Id);
		var expectedIds = Enum.GetValues<GameEventKind>();
		Check(ids.SequenceEqual(expectedIds), "Every stable event ID must have exactly one definition.");
		foreach (var definition in GameEventCatalog.AllEvents)
		{
			Check(ReferenceEquals(definition, GameEventCatalog.Get(definition.Id)), "Lookup must use the catalog entry.");
			Check(!string.IsNullOrWhiteSpace(definition.Label) && !string.IsNullOrWhiteSpace(definition.Icon),
				"Every event needs timeline metadata.");
			Check(Enum.IsDefined(definition.Rarity), "Every event needs a known rarity.");
			var weather = definition.Id is GameEventKind.ThickFog or GameEventKind.Rain or GameEventKind.Wind
				or GameEventKind.Snow or GameEventKind.Overcast;
			Check(definition.IsWeather == weather, "Only fog, rain, wind, snow and overcast may be classified as weather for independent scheduling.");
		}

		var catalogFields = typeof(GameEventCatalog).GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
		foreach (var fieldName in new[] { "<AllEvents>k__BackingField", "ById", "RarityEvents" })
		{
			var field = catalogFields.Single(item => item.Name == fieldName);
			var rebuildsOnHotload = field.IsDefined(typeof(Sandbox.SkipHotloadAttribute), inherit: false);
			Check(rebuildsOnHotload, "Catalog definitions and indexes must rebuild together rather than retain stale hotloaded event IDs.");
		}

		var world = new TestWorld();
		var actionPath = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "WeatherSources",
			path3: "GameEventActions.cs"
		);
		var actionSource = File.ReadAllText(actionPath);
		foreach (var kind in expectedIds.Where(kind => kind != GameEventKind.None))
		{
			var registration = $"[GameEventKind.{kind}]";
			var registrations = actionSource.Split(separator: registration, options: StringSplitOptions.None).Length - 1;
			Check(registrations == 1, "Each executable event needs exactly one runtime action registration.");
		}

		var quiet = GameEventCatalog.Get(GameEventKind.None);
		Check(quiet.TryStart(world) && world.Attempts == 0, "Quiet intervals must not spawn anything.");
		foreach (var kind in expectedIds.Where(kind => kind != GameEventKind.None))
		{
			var definition = GameEventCatalog.Get(kind);
			var attempts = world.Attempts;
			world.Success = false;
			Check(!definition.TryStart(world) && world.Attempts == attempts + 1, "Failed starts must propagate for retries.");
			Check(world.LastKind == kind, "Callbacks must dispatch the selected event kind.");
			world.Success = true;
			Check(definition.TryStart(world) && world.Attempts == attempts + 2, "Successful starts must use the registered callback.");
		}

		var counts = expectedIds.ToDictionary(kind => kind, _ => 0);
		var weatherCounts = expectedIds.ToDictionary(kind => kind, _ => 0);
		for (var rarity = 0; rarity < 200; rarity++)
		{
			for (var item = 0; item < 120; item++)
			{
				var definition = Roll(rarityRoll: (rarity + 0.5f) / 200f, itemRoll: (item + 0.5f) / 120f);
				counts[definition.Id]++;
				var weatherDefinition = Roll(
					rarityRoll: (rarity + 0.5f) / 200f,
					itemRoll: (item + 0.5f) / 120f,
					category: GameEventCategory.Weather
				);
				weatherCounts[weatherDefinition.Id]++;
			}
		}
		foreach (var kind in new[] { GameEventKind.None, GameEventKind.ThickFog, GameEventKind.Rain, GameEventKind.Wind, GameEventKind.Snow, GameEventKind.Overcast })
		{
			Check(weatherCounts[kind] == 4000, "Quiet, fog, rain, wind, snow and overcast must share the independent Common weather pool equally.");
		}
		Check(weatherCounts[GameEventKind.Dropship] == 0 && weatherCounts[GameEventKind.WeaponAirdrop] == 0,
			"Weather opportunities must never consume gameplay deliveries.");
		var gameplayWeatherCounts = counts.Where(item => GameEventCatalog.Get(item.Key).IsWeather);
		var gameplaySelectedWeather = gameplayWeatherCounts.Any(item => item.Value != 0);
		Check(counts[GameEventKind.None] == 13800 && !gameplaySelectedWeather,
			"Gameplay Common must stay quiet without consuming an opportunity on weather.");
		Check(counts[GameEventKind.Dropship] == 1500 && counts[GameEventKind.RescueSurvivor] == 1500
			&& counts[GameEventKind.WeaponAirdrop] == 7200,
			"Rescues and dropships split Rare equally at 6.25% each; weapon airdrops retain their 30% chance.");
		Check(Roll(rarityRoll: 0f, itemRoll: 0.49999f).Id == GameEventKind.None, "The first half of Common stays quiet.");
		Check(Roll(rarityRoll: 0f, itemRoll: 0.5f).Id == GameEventKind.None, "The second half of gameplay Common also stays quiet.");
		Check(Roll(rarityRoll: 0.57499f, itemRoll: 1f).Id == GameEventKind.None, "Gameplay Common never selects weather.");
		var weatherBoundaries = new[]
		{
			(Roll: 0.16665f, Kind: GameEventKind.None),
			(Roll: 1f / 6f, Kind: GameEventKind.ThickFog),
			(Roll: 2f / 6f, Kind: GameEventKind.Rain),
			(Roll: 3f / 6f, Kind: GameEventKind.Wind),
			(Roll: 4f / 6f, Kind: GameEventKind.Snow),
			(Roll: 5f / 6f, Kind: GameEventKind.Overcast),
			(Roll: 1f, Kind: GameEventKind.Overcast)
		};
		foreach (var boundary in weatherBoundaries)
		{
			var selected = Roll(
				rarityRoll: 0f,
				itemRoll: boundary.Roll,
				category: GameEventCategory.Weather
			);
			Check(selected.Id == boundary.Kind, "The independent weather pool must preserve all six item boundaries and the upper endpoint.");
		}
		Check(Roll(rarityRoll: 0.57499f, itemRoll: 0f).Id == GameEventKind.None, "Common ends below 57.5%.");
		Check(Roll(rarityRoll: 0.575f, itemRoll: 0f).Id == GameEventKind.WeaponAirdrop, "57.5% starts the weapon airdrop interval.");
		Check(Roll(rarityRoll: 0.87499f, itemRoll: 1f).Id == GameEventKind.WeaponAirdrop, "Uncommon selects weapon airdrops throughout its 30% interval.");
		Check(Roll(rarityRoll: 0.875f, itemRoll: 0f).Id == GameEventKind.Dropship, "87.5% starts the enemy dropship interval.");
		Check(Roll(rarityRoll: 1f, itemRoll: 0.49999f).Id == GameEventKind.Dropship, "The lower Rare half selects dropships.");
		Check(Roll(rarityRoll: 1f, itemRoll: 0.5f).Id == GameEventKind.RescueSurvivor, "The upper Rare half starts with rescues.");
		Check(Roll(rarityRoll: 1f, itemRoll: 1f).Id == GameEventKind.RescueSurvivor, "The upper RNG endpoint is supported.");
		Check(counts[GameEventKind.Boss] == 0 && !GameEventCatalog.Get(GameEventKind.Boss).RandomEligible,
			"The fixed boss must never dilute random event probabilities.");
		Check(GameEventCatalog.Get(GameEventKind.Boss).ArrivalMoment == "Boss spawned",
			"The shared arrival path must preserve the boss's round moment.");

		var allRarities = Enum.GetValues<GameRarity>()
			.Select(rarity => new RarityBucket(id: rarity, chance: 1f)).ToArray();
		foreach (var rarityRoll in new[] { 0f, 0.5f, 1f })
		{
			foreach (var itemRoll in new[] { 0f, 0.5f, 1f })
			{
				var definition = Roll(
					rarityRoll: rarityRoll,
					itemRoll: itemRoll,
					rarities: allRarities
				);
				Check(definition.Id != GameEventKind.Boss,
					"Even enabling every rarity must never make the fixed-only boss randomly eligible.");
			}
		}
	}

	internal static void RescueSurvivors()
	{
		var definition = GameEventCatalog.Get(GameEventKind.RescueSurvivor);
		Check((int)definition.Id == 9 && definition.Rarity == GameRarity.Rare && definition.RandomEligible,
			"Rescues must append a stable ID in the shared Rare pool.");
		foreach (var timeRoll in new[] { 0f, 0.5f, 1f })
		{
			var schedule = RandomSchedule();
			var openingRolls = new Queue<float>(new[] { 0.875f, 0.5f, timeRoll });
			var opening = schedule.Advance(elapsedSeconds: 0f, random: () => openingRolls.Dequeue());
			Check(opening.Count == 1 && opening[0].Kind == GameEventKind.RescueSurvivor
				&& opening[0].Seconds == 90f + 90f * timeRoll && openingRolls.Count == 0,
				"Rescues must use shared opening timing without extra draws or guaranteed arrivals.");
			var recurringRolls = new Queue<float>(new[] { 1f, 1f, timeRoll });
			var recurring = schedule.Advance(elapsedSeconds: opening[0].Seconds, random: () => recurringRolls.Dequeue());
			Check(recurring.Count == 1 && recurring[0].Kind == GameEventKind.RescueSurvivor
				&& recurring[0].Seconds == opening[0].Seconds + 90f + 90f * timeRoll && recurringRolls.Count == 0,
				"Later rescue events must remain available for acquiring multiple companions.");
			Check(schedule.Advance(elapsedSeconds: opening[0].Seconds, random: UnexpectedRoll).Count == 0,
				"Consumed rescue opportunities must not duplicate survivors.");
		}
	}

	internal static void ThickFog()
	{
		var definition = GameEventCatalog.Get(GameEventKind.ThickFog);
		Check((int)GameEventKind.ThickFog == 4 && definition.Rarity == GameRarity.Common && definition.RandomEligible,
			"Thick fog must retain its stable ID and Common rarity.");
		Check(definition.IsWeather, "Fog must use the independent weather pool.");
		Check(definition.Label == "Thick fog" && definition.Icon == "foggy"
			&& definition.ArrivalMoment == "Thick fog rolled in", "Weather needs its own timeline and arrival metadata.");

		foreach (var timeRoll in new[] { 0f, 0.5f, 1f })
		{
			var schedule = new GameEventSchedule(category: GameEventCategory.Weather);
			var openingRolls = new Queue<float>(new[] { 0f, 0.25f, timeRoll });
			var opening = schedule.Advance(elapsedSeconds: 0f, random: () => openingRolls.Dequeue());
			Check(opening.Count == 1 && opening[0].Kind == GameEventKind.ThickFog
				&& !opening[0].Occurred && !opening[0].IsFixed, "Common fog must use the weather opening draw.");
			Check(opening[0].Seconds == 90f + 90f * timeRoll && openingRolls.Count == 0,
				"Fog must consume exactly rarity, item and delay rolls with its own opening timing.");
			var recurringRolls = new Queue<float>(new[] { 0.57499f, 0.25f, timeRoll });
			var recurring = schedule.Advance(elapsedSeconds: opening[0].Seconds, random: () => recurringRolls.Dequeue());
			Check(recurring.Count == 1 && recurring[0].Kind == GameEventKind.ThickFog
				&& recurring[0].Seconds == opening[0].Seconds + 90f + 90f * timeRoll && recurringRolls.Count == 0,
				"Fog must use the weather slot's Common draw and exact delay endpoints.");
			var repeated = schedule.Advance(elapsedSeconds: opening[0].Seconds, random: UnexpectedRoll);
			Check(repeated.Count == 0,
				"Consumed weather slots must never reroll.");
		}

		var path = System.IO.Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "EnemyPrefabs",
			path3: "game.scene"
		);
		var json = System.IO.File.ReadAllText(path);
		using var document = System.Text.Json.JsonDocument.Parse(json);
		var objects = document.RootElement.GetProperty("GameObjects").EnumerateArray()
			.Where(obj => obj.TryGetProperty("Components", out _)).ToArray();
		var manager = objects.Single(obj => obj.GetProperty("Components").EnumerateArray()
			.Any(component => component.GetProperty("__type").GetString() == "GameManager"));
		var controller = manager.GetProperty("Components").EnumerateArray()
			.Single(component => component.GetProperty("__type").GetString() == "GameFog");
		var components = objects.SelectMany(obj => obj.GetProperty("Components").EnumerateArray()).ToArray();
		var fogs = components.Where(component => component.GetProperty("__type").GetString() == "Sandbox.Fog").ToArray();
		Check(fogs.Length == 1, "The scene must author one native fog component, not procedural banks or layers.");
		Check(!components.Any(component => component.GetProperty("__type").GetString() == "Sandbox.VolumetricFogVolume"),
			"Height fog must not depend on generated volumetric banks.");
		var fog = fogs[0];
		var fogId = fog.GetProperty("__guid").GetString();
		Check(controller.GetProperty("TargetFog").GetProperty("component_id").GetString() == fogId,
			"The event controller must reference the scene-authored native fog.");
		var baseline = controller.GetProperty("BaselineOpacity").GetSingle();
		var peak = controller.GetProperty("PeakOpacity").GetSingle();
		Check(baseline > 0f && peak > baseline && peak <= 1f,
			"Fog must have a subtle nonzero baseline and a stronger event peak.");
		var color = fog.GetProperty("HeightColor").GetString().Split(',');
		var authoredOpacity = float.Parse(color[3], System.Globalization.CultureInfo.InvariantCulture);
		Check(fog.GetProperty("__enabled").GetBoolean() && authoredOpacity == baseline,
			"Ambient fog must already be enabled at baseline outside runtime events.");
		Check(fog.GetProperty("FogEnabled").GetBoolean() && fog.GetProperty("HeightEnabled").GetBoolean()
			&& !fog.GetProperty("DistanceEnabled").GetBoolean(),
			"Fog must use world height rather than camera distance for consistent arena-wide coverage.");
	}

	internal static void Overcast()
	{
		var definition = GameEventCatalog.Get(GameEventKind.Overcast);
		Check(definition.IsWeather && definition.RandomEligible, "Overcast must be acquired only through weather opportunities.");
		var rarities = new[] { new RarityBucket(id: GameRarity.Common, chance: 1f) };
		var samples = new[]
		{
			(0f, GameEventKind.None),
			(0.16665f, GameEventKind.None),
			(0.16667f, GameEventKind.ThickFog),
			(0.33332f, GameEventKind.ThickFog),
			(0.33334f, GameEventKind.Rain),
			(0.49999f, GameEventKind.Rain),
			(0.5f, GameEventKind.Wind),
			(0.66665f, GameEventKind.Wind),
			(0.66667f, GameEventKind.Snow),
			(0.83332f, GameEventKind.Snow),
			(0.83334f, GameEventKind.Overcast),
			(1f, GameEventKind.Overcast)
		};
		foreach (var (itemRoll, expected) in samples)
		{
			var rolls = new Queue<float>(new[] { 0f, itemRoll });
			var selected = GameEventCatalog.Roll(
				rarities: rarities,
				random: () => rolls.Dequeue(),
				category: GameEventCategory.Weather
			);
			Check(selected.Id == expected && rolls.Count == 0, "Weather Common must divide equally between quiet and all five weather kinds.");
			var gameplay = Roll(rarityRoll: 0f, itemRoll: itemRoll);
			Check(gameplay.Id == GameEventKind.None, "Overcast must never dilute gameplay event probabilities.");
		}
		var world = new TestWorld { Success = false };
		Check(!definition.TryStart(world) && world.LastKind == GameEventKind.Overcast,
			"Overcast failure must reach the real dispatcher and remain retryable.");
		world.Success = true;
		Check(definition.TryStart(world) && world.Attempts == 2, "Successful overcast must use the shared event arrival path.");
	}

	internal static void WeaponAirdrops()
	{
		Check(GameEventCatalog.Get(GameEventKind.WeaponAirdrop).Rarity == GameRarity.Uncommon,
			"Weapon airdrops must use their own rarity bucket so their chance can increase independently of enemy dropships.");
		foreach (var timeRoll in new[] { 0f, 0.5f, 1f })
		{
			var schedule = RandomSchedule();
			var openingRolls = new Queue<float>(new[] { 0.575f, 0.5f, timeRoll });
			var opening = schedule.Advance(elapsedSeconds: 0f, random: () => openingRolls.Dequeue());
			Check(opening.Count == 1 && opening[0].Kind == GameEventKind.WeaponAirdrop && !opening[0].Occurred,
				"Weapon airdrops must be scheduled by the shared opening slot, not a separate guarantee.");
			Check(opening[0].Seconds == 90f + 90f * timeRoll && openingRolls.Count == 0,
				"Weapon airdrops must use the shared opening delay and consume exactly three rolls.");
			Check(schedule.Advance(elapsedSeconds: 60f, random: UnexpectedRoll).Count == 0,
				"One minute must not inject an extra guaranteed weapon event.");

			var recurringRolls = new Queue<float>(new[] { 0.87499f, 1f, timeRoll });
			var recurring = schedule.Advance(elapsedSeconds: opening[0].Seconds, random: () => recurringRolls.Dequeue());
			Check(recurring.Count == 1 && recurring[0].Kind == GameEventKind.WeaponAirdrop && !recurring[0].Occurred,
				"Recurring slots must be able to select weapon airdrops.");
			Check(recurring[0].Seconds == opening[0].Seconds + 90f + 90f * timeRoll && recurringRolls.Count == 0,
				"Weapon airdrops must use recurring slot timing rather than fixed arrival times.");
			Check(schedule.Advance(elapsedSeconds: opening[0].Seconds, random: UnexpectedRoll).Count == 0,
				"Consumed weapon slots must not roll twice.");
		}
	}

	internal static void Schedule()
	{
		foreach (var roll in new[] { 0f, 0.5f, 1f })
		{
			var firstSchedule = RandomSchedule();
			var firstRolls = new Queue<float>(new[] { 0.875f, 0f, roll });
			var first = firstSchedule.Advance(elapsedSeconds: 0f, random: () => firstRolls.Dequeue());
			Check(first.Count == 1 && first[0].Kind == GameEventKind.Dropship && !first[0].Occurred,
				"The opening slot must use a rarity/item draw, just like recurring slots.");
			Check(first[0].Seconds == 90f + 90f * roll, "Opening dropships must be scheduled uniformly from 90 through 180 seconds.");
			Check(firstRolls.Count == 0, "Opening slots must consume rarity, item and timestamp rolls.");
			Check(firstSchedule.NextRollSeconds == first[0].Seconds,
				"The next opportunity must be anchored to the previous scheduled timestamp.");
			var beforeArrival = first[0].Seconds - 0.01f;
			Check(firstSchedule.Advance(elapsedSeconds: beforeArrival, random: UnexpectedRoll).Count == 0,
				"The next delay must not be sampled before the current opportunity.");
			var nextRolls = new Queue<float>(new[] { 0.875f, 0f, 1f - roll });
			var next = firstSchedule.Advance(elapsedSeconds: first[0].Seconds, random: () => nextRolls.Dequeue());
			Check(next.Count == 1 && next[0].Seconds - first[0].Seconds == 90f + 90f * (1f - roll)
				&& nextRolls.Count == 0, "Successive events must be separated by their independently sampled 90-180 second delays.");
		}

		var schedule = RandomSchedule();
		var openingRolls = new Queue<float>(new[] { 0.57499f, 0f, 1f });
		var opening = schedule.Advance(elapsedSeconds: 0f, random: () => openingRolls.Dequeue());
		Check(opening.Count == 0
			&& openingRolls.Count == 0 && schedule.NextRollSeconds == 180f,
			"Quiet outcomes must consume a delay roll to advance the randomized cadence.");
		Check(schedule.Advance(elapsedSeconds: 0f, random: UnexpectedRoll).Count == 0, "The opening slot must never reroll.");
		Check(schedule.Advance(elapsedSeconds: 179.99f, random: UnexpectedRoll).Count == 0, "No roll before the boundary.");
		var quietRolls = new Queue<float>(new[] { 0f, 0f, 0f });
		var quiet = schedule.Advance(elapsedSeconds: 180f, random: () => quietRolls.Dequeue());
		Check(quiet.Count == 0 && quietRolls.Count == 0 && schedule.NextRollSeconds == 270f,
			"Quiet opportunities must sample their next delay without adding timeline events.");
		Check(schedule.Advance(elapsedSeconds: 180f, random: UnexpectedRoll).Count == 0, "A boundary must never reroll.");

		var rolls = new Queue<float>(new[] { 1f, 0f, 0f, 1f, 0f, 1f });
		var caughtUp = schedule.Advance(elapsedSeconds: 360f, random: () => rolls.Dequeue());
		Check(caughtUp.Count == 2 && rolls.Count == 0, "Frame skips must catch up every randomized opportunity.");
		Check(caughtUp[0].Seconds == 360f && caughtUp[1].Seconds == 540f,
			"Catch-up must accumulate sampled delays rather than restart the cadence at the current frame.");
		Check(caughtUp.All(item => item.Kind == GameEventKind.Dropship && !item.Occurred),
			"Scheduling multiple ships must not depend on existing ships or mark an event as executed.");
		Check(schedule.NextRollSeconds == 540f, "Catch-up must preserve the next sampled boundary.");
		Check(schedule.Advance(elapsedSeconds: 539f, random: UnexpectedRoll).Count == 0, "Old windows must stay consumed.");

		var quietRound = RandomSchedule(new[]
		{
			new GameEventSlot
			{
				RepeatIntervalSeconds = 300f,
				Rarities = new[] { new RarityBucket(id: GameRarity.Common, chance: 1f) }
			}
		});
		Check(quietRound.Advance(elapsedSeconds: 1800f, random: () => 0f).Count == 0,
			"An entire round can stay quiet when every Common item draw selects quiet.");
	}

	internal static void Slots()
	{
		var firstDefaults = GameEventSchedule.DefaultSlots;
		var nextDefaults = GameEventSchedule.DefaultSlots;
		Check(GameEventSchedule.MinimumIntervalSeconds == 90f && GameEventSchedule.MaximumIntervalSeconds == 180f
			&& firstDefaults.Count == 1, "Default random opportunities must share one 90-180 second cadence.");
		Check(firstDefaults[0].FirstRollSeconds == 0f && firstDefaults[0].MinimumDelaySeconds == 90f
			&& firstDefaults[0].MaximumDelaySeconds == 180f && firstDefaults[0].RepeatIntervalSeconds == 0f
			&& firstDefaults[0].RepeatAfterDelay, "The opening and subsequent opportunities must each sample the same delay range.");
		Check(!ReferenceEquals(firstDefaults, nextDefaults) && !ReferenceEquals(firstDefaults[0], nextDefaults[0]),
			"Round defaults must be rebuilt from current code, not cached static values preserved by engine hotload.");
		var common = new List<RarityBucket> { new(id: GameRarity.Common, chance: 1f) };
		var rare = new List<RarityBucket> { new(id: GameRarity.Rare, chance: 1f) };
		var slots = new List<GameEventSlot>
		{
			new()
			{
				FirstRollSeconds = 0f,
				RepeatIntervalSeconds = 100f,
				Rarities = common
			},
			new()
			{
				FirstRollSeconds = 50f,
				MinimumDelaySeconds = 20f,
				MaximumDelaySeconds = 40f,
				RepeatIntervalSeconds = 100f,
				Rarities = rare
			}
		};
		var schedule = RandomSchedule(slots);
		common.Clear();
		common.Add(new RarityBucket(id: GameRarity.Rare, chance: 1f));
		rare.Clear();
		slots.Clear();
		var rolls = new Queue<float>(new[] { 0f, 0f, 0f, 0f, 0.25f, 0f, 0f, 0f, 0f, 0.75f });
		var events = schedule.Advance(elapsedSeconds: 150f, random: () => rolls.Dequeue());
		Check(events.Count == 2 && events[0].Seconds == 75f && events[1].Seconds == 185f,
			"Slots must retain their own timing and rarity snapshots, independent of subsequent configuration edits.");
		Check(rolls.Count == 0 && schedule.NextRollSeconds == 200f,
			"Catch-up must interleave due slots chronologically and preserve independent cadences.");
		Check(schedule.Advance(elapsedSeconds: 150f, random: UnexpectedRoll).Count == 0, "Consumed slots must not reroll.");

		var noSlots = RandomSchedule(Array.Empty<GameEventSlot>());
		Check(noSlots.Advance(elapsedSeconds: 1000f, random: UnexpectedRoll).Count == 0,
			"An explicitly empty slot configuration must disable events.");

		var oneShot = RandomSchedule(new[]
		{
			new GameEventSlot
			{
				FirstRollSeconds = 10f,
				MinimumDelaySeconds = 2f,
				MaximumDelaySeconds = 4f,
				Rarities = new[] { new RarityBucket(id: GameRarity.Rare, chance: 1f) }
			}
		});
		Check(oneShot.Advance(elapsedSeconds: 9f, random: UnexpectedRoll).Count == 0, "Slots must honor custom start times.");
		var once = oneShot.Advance(elapsedSeconds: 10f, random: () => 0.5f);
		Check(once.Count == 1 && once[0].Seconds == 13f, "Slot delays must determine event timestamps.");
		Check(oneShot.Advance(elapsedSeconds: 1000f, random: UnexpectedRoll).Count == 0
			&& float.IsPositiveInfinity(oneShot.NextRollSeconds), "Zero repeat intervals must execute only once.");
	}

	internal static void RandomCadence()
	{
		var schedule = RandomSchedule();
		var elapsed = 0f;
		var rarityRolls = new[] { 0f, 0f, 0.7f, 1f };
		for (var i = 0; i < 1000; i++)
		{
			var timeRoll = (i * 37 % 101) / 100f;
			var rarityRoll = rarityRolls[i % rarityRolls.Length];
			var itemRoll = i % 2 == 0 ? 0f : 1f;
			var rolls = new Queue<float>(new[] { rarityRoll, itemRoll, timeRoll });
			var events = schedule.Advance(elapsedSeconds: elapsed, random: () => rolls.Dequeue());
			var gap = schedule.NextRollSeconds - elapsed;
			var expectedGap = 90f + 90f * timeRoll;
			Check(gap >= 90f && gap <= 180f && Math.Abs(gap - expectedGap) < 0.02f,
				"Every opportunity, including quiet, must independently sample a delay within 90-180 seconds.");
			Check(rolls.Count == 0 && events.Count == (i % 4 < 2 ? 0 : 1),
				"All event kinds and quiet must consume exactly rarity, item and delay rolls.");
			Check(events.All(item => item.Seconds == schedule.NextRollSeconds && !item.IsFixed && !item.Occurred),
				"Non-quiet outcomes must use the same timestamp as the next opportunity.");
			Check(schedule.Advance(elapsedSeconds: elapsed, random: UnexpectedRoll).Count == 0,
				"Repeated updates must not resample an interval.");
			elapsed = schedule.NextRollSeconds;
		}

		var fineSchedule = RandomSchedule();
		var fineRandom = new Random(73);
		var fineEvents = new List<GameScheduledEvent>();
		for (var seconds = 0f; seconds <= 1800f; seconds += 15f)
		{
			var events = fineSchedule.Advance(elapsedSeconds: seconds, random: fineRandom.NextSingle);
			fineEvents.AddRange(events);
		}
		var coarseSchedule = RandomSchedule();
		var coarseRandom = new Random(73);
		var coarseEvents = coarseSchedule.Advance(elapsedSeconds: 1800f, random: coarseRandom.NextSingle);
		Check(fineEvents.SequenceEqual(coarseEvents) && fineSchedule.NextRollSeconds == coarseSchedule.NextRollSeconds,
			"Randomized schedules must produce identical timestamps and RNG consumption regardless of frame skips.");
	}

	internal static void EmptyRarities()
	{
		var rarities = new[]
		{
			new RarityBucket(id: GameRarity.Common, chance: 0.3f),
			new RarityBucket(id: GameRarity.Epic, chance: 0.6f),
			new RarityBucket(id: GameRarity.Rare, chance: 0.1f)
		};
		var ships = 0;
		for (var i = 0; i < 10000; i++)
		{
			var definition = Roll(
				rarityRoll: (i + 0.5f) / 10000f,
				itemRoll: 0f,
				rarities: rarities
			);
			if (definition.Id == GameEventKind.Dropship)
			{
				ships++;
			}
		}
		Check(ships == 2500, "Empty rarity weight must redistribute proportionally among populated buckets.");
		var rareSlot = RandomSchedule(new[]
		{
			new GameEventSlot
			{
				Rarities = new[]
				{
					new RarityBucket(id: GameRarity.Legendary, chance: 0.9f),
					new RarityBucket(id: GameRarity.Rare, chance: 0.1f)
				}
			}
		});
		var events = rareSlot.Advance(elapsedSeconds: 0f, random: () => 0f);
		Check(events.Count == 1 && events[0].Kind == GameEventKind.Dropship,
			"The scheduler must use the same empty-bucket redistribution as catalog draws.");
	}

	internal static void WeatherSchedules()
	{
		var gameplay = new GameEventSchedule();
		var weather = new GameEventSchedule(category: GameEventCategory.Weather);
		var gameplayOpeningRolls = new Queue<float>(new[] { 1f, 0f, 0f });
		var weatherOpeningRolls = new Queue<float>(new[] { 0f, 1f, 0f });
		var gameplayOpening = gameplay.Advance(elapsedSeconds: 0f, random: () => gameplayOpeningRolls.Dequeue());
		var weatherOpening = weather.Advance(elapsedSeconds: 0f, random: () => weatherOpeningRolls.Dequeue());
		var firstWeather = weatherOpening.Single();
		Check(gameplayOpening.Any(item => item.Kind == GameEventKind.Dropship && item.Seconds == 90f)
			&& firstWeather.Kind == GameEventKind.Overcast && firstWeather.Seconds == 90f,
			"Weather and gameplay must both occupy the same first arrival time without displacing either slot.");

		for (var elapsed = 90f; elapsed <= 450f; elapsed += 90f)
		{
			var weatherRolls = new Queue<float>(new[] { 0f, 1f, 0f });
			var weatherEvents = weather.Advance(elapsedSeconds: elapsed, random: () => weatherRolls.Dequeue());
			Check(weatherEvents.Count == 1 && weatherEvents[0].Kind == GameEventKind.Overcast
				&& weatherEvents[0].Seconds == elapsed + 90f,
				"Every weather opportunity must stay independent, including inside the gameplay boss reservation.");
			Check(gameplay.NextRollSeconds == elapsed,
				"Advancing weather must not consume or move the gameplay deadline.");
			var gameplayRolls = new Queue<float>(new[] { 1f, 0f, 0f });
			var gameplayEvents = gameplay.Advance(elapsedSeconds: elapsed, random: () => gameplayRolls.Dequeue());
			var reserved = gameplay.IsReserved(elapsed + 90f);
			Check(gameplayEvents.Count == (reserved ? 0 : 1)
				&& gameplayEvents.All(item => item.Kind == GameEventKind.Dropship && item.Seconds == elapsed + 90f),
				"Gameplay must keep its original timing and reservation behavior alongside weather.");
		}
		Check(gameplay.IsReserved(300f) && !weather.IsReserved(300f),
			"Boss cooldown reservations must never suppress weather.");

		var resumedWeather = new GameEventSchedule(category: GameEventCategory.Weather);
		resumedWeather.Resume(slotRollSeconds: weather.SlotRollSeconds);
		var due = weather.NextRollSeconds;
		Check(resumedWeather.Advance(elapsedSeconds: due - 0.01f, random: UnexpectedRoll).Count == 0,
			"A new host must not replay consumed weather opportunities.");
		var expected = weather.Advance(elapsedSeconds: due, random: () => 1f);
		var actual = resumedWeather.Advance(elapsedSeconds: due, random: () => 1f);
		Check(expected.SequenceEqual(actual) && weather.NextRollSeconds == resumedWeather.NextRollSeconds,
			"Weather must resume independently at the replicated deadline.");
		var freshWeather = new GameEventSchedule(category: GameEventCategory.Weather);
		Check(freshWeather.NextRollSeconds == 0f && gameplay.NextRollSeconds == due,
			"A new round must receive fresh weather state without changing the existing gameplay schedule.");

		var allRarities = Enum.GetValues<GameRarity>().Select(rarity => new RarityBucket(id: rarity, chance: 1f)).ToArray();
		foreach (var category in Enum.GetValues<GameEventCategory>())
		{
			foreach (var roll in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
			{
				var selected = GameEventCatalog.Roll(
					rarities: allRarities,
					random: () => roll,
					category: category
				);
				Check(selected.Id == GameEventKind.None || selected.IsWeather == (category == GameEventCategory.Weather),
					"Neither category may select an executable event from the other category, even with every rarity enabled.");
			}
		}
		Throws<ArgumentException>(() => new GameEventSchedule(
			fixedEvents: new[] { new GameFixedEvent { Kind = GameEventKind.ThickFog } }
		));
		Throws<ArgumentOutOfRangeException>(() => new GameEventSchedule(category: (GameEventCategory)99));
	}

	internal static void Resume()
	{
		var original = new GameEventSchedule();
		var openingRolls = new Queue<float>(new[] { 1f, 0f, 0f });
		var opening = original.Advance(elapsedSeconds: 0f, random: () => openingRolls.Dequeue());
		Check(opening.Count(item => item.IsFixed) == 1, "The original host must schedule the boss.");

		var resumed = new GameEventSchedule();
		resumed.Resume(slotRollSeconds: original.SlotRollSeconds);
		var beforeRoll = original.NextRollSeconds - 0.01f;
		Check(resumed.Advance(elapsedSeconds: beforeRoll, random: UnexpectedRoll).Count == 0,
			"A new host must not schedule a second boss or reroll consumed slots.");
		Check(resumed.IsReserved(300f), "A new host must keep the boss reservation.");

		var nextRolls = new[] { 1f, 0f, 0.5f };
		var originalRolls = new Queue<float>(nextRolls);
		var resumedRolls = new Queue<float>(nextRolls);
		var expected = original.Advance(elapsedSeconds: original.NextRollSeconds, random: () => originalRolls.Dequeue());
		var actual = resumed.Advance(elapsedSeconds: resumed.NextRollSeconds, random: () => resumedRolls.Dequeue());
		Check(expected.Count == 1 && actual.SequenceEqual(expected) && resumed.NextRollSeconds == original.NextRollSeconds,
			"A new host must continue exactly where the previous host left off.");

		Throws<ArgumentNullException>(() => new GameEventSchedule().Resume(slotRollSeconds: null));
		foreach (var rolls in new[] { Array.Empty<float>(), new[] { 1f, 2f }, new[] { -1f }, new[] { float.NaN } })
		{
			Throws<ArgumentException>(() => new GameEventSchedule().Resume(slotRollSeconds: rolls));
		}
	}

	internal static void Invalid()
	{
		Throws<ArgumentOutOfRangeException>(() => GameEventCatalog.Get((GameEventKind)99));
		var rarities = GameEventSchedule.DefaultSlots[0].Rarities;
		Throws<ArgumentNullException>(() => GameEventCatalog.Roll(rarities: rarities, random: null));
		Throws<ArgumentNullException>(() => GameEventCatalog.Roll(rarities: null, random: () => 0f));
		Throws<ArgumentException>(() => GameEventCatalog.Roll(rarities: Array.Empty<RarityBucket>(), random: () => 0f));
		foreach (var buckets in new[]
		{
			new RarityBucket[] { null },
			new[] { new RarityBucket(id: GameRarity.Common, chance: 0f) },
			new[] { new RarityBucket(id: GameRarity.Epic, chance: 1f) },
			new[]
			{
				new RarityBucket(id: GameRarity.Common, chance: 0.5f),
				new RarityBucket(id: GameRarity.Common, chance: 0.5f)
			}
		})
		{
			Throws<ArgumentException>(() => GameEventCatalog.Roll(rarities: buckets, random: UnexpectedRoll));
			Throws<ArgumentException>(() => RandomSchedule(new[] { new GameEventSlot { Rarities = buckets } }));
		}
		foreach (var value in new[] { -0.1f, 1.1f, float.NaN, float.PositiveInfinity })
		{
			Throws<ArgumentOutOfRangeException>(() => Roll(rarityRoll: value, itemRoll: 0f));
			Throws<ArgumentOutOfRangeException>(() => Roll(rarityRoll: 0f, itemRoll: value));
			var schedule = RandomSchedule();
			Throws<ArgumentOutOfRangeException>(() => schedule.Advance(elapsedSeconds: 0f, random: () => value));
			var timeRolls = new Queue<float>(new[] { 1f, 0f, value });
			Throws<ArgumentOutOfRangeException>(() => schedule.Advance(elapsedSeconds: 0f, random: () => timeRolls.Dequeue()));
			var quietTimeRolls = new Queue<float>(new[] { 0f, 0f, value });
			Throws<ArgumentOutOfRangeException>(() => schedule.Advance(elapsedSeconds: 0f, random: () => quietTimeRolls.Dequeue()));
		}

		foreach (var elapsed in new[] { -1f, float.NaN, float.PositiveInfinity })
		{
			var schedule = RandomSchedule();
			Throws<ArgumentOutOfRangeException>(() => schedule.Advance(elapsedSeconds: elapsed, random: UnexpectedRoll));
		}
		var missingRandom = RandomSchedule();
		Throws<ArgumentNullException>(() => missingRandom.Advance(elapsedSeconds: 0f, random: null));
		foreach (var slot in new[]
		{
			null,
			new GameEventSlot { FirstRollSeconds = -1f, Rarities = rarities },
			new GameEventSlot { FirstRollSeconds = float.NaN, Rarities = rarities },
			new GameEventSlot { MinimumDelaySeconds = -1f, Rarities = rarities },
			new GameEventSlot { MinimumDelaySeconds = 10f, MaximumDelaySeconds = 5f, Rarities = rarities },
			new GameEventSlot { MaximumDelaySeconds = float.PositiveInfinity, Rarities = rarities },
			new GameEventSlot { RepeatIntervalSeconds = -1f, Rarities = rarities },
			new GameEventSlot { RepeatIntervalSeconds = float.NaN, Rarities = rarities },
			new GameEventSlot { RepeatAfterDelay = true, Rarities = rarities },
			new GameEventSlot
			{
				MinimumDelaySeconds = 1f,
				MaximumDelaySeconds = 2f,
				RepeatIntervalSeconds = 1f,
				RepeatAfterDelay = true,
				Rarities = rarities
			},
			new GameEventSlot
			{
				FirstRollSeconds = 1e20f,
				MinimumDelaySeconds = 1f,
				MaximumDelaySeconds = 2f,
				RepeatAfterDelay = true,
				Rarities = rarities
			},
			new GameEventSlot { Rarities = null }
		})
		{
			Throws<ArgumentException>(() => RandomSchedule(new[] { slot }));
		}
	}

	internal static void FixedEvents()
	{
		var defaults = GameEventSchedule.DefaultFixedEvents;
		var nextDefaults = GameEventSchedule.DefaultFixedEvents;
		Check(!ReferenceEquals(defaults, nextDefaults) && !ReferenceEquals(defaults[0], nextDefaults[0]),
			"Fixed defaults must also rebuild current tuning for each new round.");
		Check(defaults.Count == 1 && defaults[0].Kind == GameEventKind.Boss && defaults[0].StartAtSeconds == 300f,
			"Only the boss at five minutes may be guaranteed by the default schedule.");
		Check(defaults[0].PaddingBeforeSeconds == 30f && defaults[0].PaddingAfterSeconds == 30f,
			"The default boss reserves thirty seconds on either side.");

		foreach (var roll in new[] { 0f, 0.75f, 1f })
		{
			var schedule = new GameEventSchedule();
			var opening = schedule.Advance(elapsedSeconds: 0f, random: () => roll);
			Check(opening.Count(item => item.Kind == GameEventKind.Boss) == 1,
				"The boss must appear in the opening timeline regardless of the random draw.");
			var boss = opening.Single(item => item.Kind == GameEventKind.Boss);
			Check(boss.Seconds == 300f && boss.IsFixed && !boss.Occurred,
				"Fixed scheduling must not mark the boss as already spawned.");
			Check(opening.All(item => item.Kind != GameEventKind.ThickFog || !item.IsFixed && item.Seconds >= 90f),
				"Fog must only come from random slots, never a guaranteed early arrival.");
			Check(schedule.Advance(elapsedSeconds: 30f, random: UnexpectedRoll).Count == 0,
				"Thirty seconds must not inject a fog occurrence or consume another random draw.");
			var later = schedule.Advance(elapsedSeconds: 1800f, random: () => roll);
			Check(later.All(item => item.Kind != GameEventKind.Boss),
				"Catch-up and recurring slots must never inject another boss.");
			Check(later.All(item => item.Kind != GameEventKind.ThickFog || !item.IsFixed),
				"Recurring fog must also remain random-only.");
		}

		var fixedOnly = new GameEventSchedule(slots: Array.Empty<GameEventSlot>());
		var initial = fixedOnly.Advance(elapsedSeconds: 0f, random: UnexpectedRoll);
		Check(initial.Count == 1 && initial[0].Kind == GameEventKind.Boss && initial[0].Seconds == 300f && initial[0].IsFixed,
			"Disabling random slots must leave only the fixed boss, with no weather.");
		foreach (var elapsed in new[] { 29f, 30f, 31f, 299f, 300f, 301f, 600f })
		{
			Check(fixedOnly.Advance(elapsedSeconds: elapsed, random: UnexpectedRoll).Count == 0,
				"Crossing the boss deadline must not schedule duplicate occurrences.");
		}

		var lateSchedule = new GameEventSchedule(slots: Array.Empty<GameEventSlot>());
		var caughtUp = lateSchedule.Advance(elapsedSeconds: 500f, random: UnexpectedRoll);
		Check(caughtUp.Count == 1 && caughtUp[0].Kind == GameEventKind.Boss && caughtUp[0].Seconds == 300f && caughtUp[0].IsFixed,
			"A first advance after the boss deadline must retain its original timestamp without adding weather.");
		Check(lateSchedule.Advance(elapsedSeconds: 600f, random: UnexpectedRoll).Count == 0,
			"Fixed events are emitted only once, even without random slots.");
	}

	internal static void Reservations()
	{
		foreach (var timeRoll in new[] { 0f, 0.5f, 1f })
		{
			var schedule = new GameEventSchedule();
			var openingRolls = new Queue<float>(new[] { 1f, 0f, 0f });
			var opening = schedule.Advance(elapsedSeconds: 0f, random: () => openingRolls.Dequeue());
			Check(opening.Count == 2 && openingRolls.Count == 0,
				"The opening must retain both the fixed boss and the selected random event.");
			var boundary = 90f;
			for (var i = 0; i < 5; i++)
			{
				var rolls = new Queue<float>(new[] { 1f, 0f, timeRoll });
				var events = schedule.Advance(elapsedSeconds: boundary, random: () => rolls.Dequeue());
				var seconds = boundary + 90f + 90f * timeRoll;
				var blocked = seconds >= 270f && seconds <= 330f;
				Check(events.Count == (blocked ? 0 : 1) && rolls.Count == 0,
					"Randomized default delays must still discard boss-reservation collisions without rerolling.");
				Check(events.All(item => !item.IsFixed && item.Seconds == seconds),
					"Unblocked default events must retain their timestamps without duplicating the boss.");
				Check(schedule.NextRollSeconds == seconds,
					"Reservation collisions must consume the sampled delay without shifting or restarting the cadence.");
				boundary = seconds;
			}
		}

		var reservations = new List<GameFixedEvent>
		{
			new()
			{
				Kind = GameEventKind.Boss,
				StartAtSeconds = 300f,
				PaddingBeforeSeconds = 30f,
				PaddingAfterSeconds = 30f
			}
		};
		foreach (var seconds in new[] { 269.99f, 270f, 300f, 330f, 330.01f })
		{
			var schedule = new GameEventSchedule(
				slots: new[]
				{
					new GameEventSlot
					{
						MinimumDelaySeconds = seconds,
						MaximumDelaySeconds = seconds,
						Rarities = new[] { new RarityBucket(id: GameRarity.Rare, chance: 1f) }
					}
				},
				fixedEvents: reservations
			);
			var rolls = new Queue<float>(new[] { 0f, 0f, 0f });
			var events = schedule.Advance(elapsedSeconds: 0f, random: () => rolls.Dequeue());
			var blocked = seconds >= 270f && seconds <= 330f;
			Check(events.Count == (blocked ? 1 : 2) && events.Count(item => item.IsFixed) == 1,
				"Random timestamps in the inclusive reservation must be skipped, never the guaranteed event.");
			Check(rolls.Count == 0, "A collision consumes its original draw without rerolling.");
			Check(schedule.IsReserved(seconds) == blocked,
				"Runtime start checks must use the same lock boundaries as scheduling.");
			Check(schedule.Advance(elapsedSeconds: 1000f, random: UnexpectedRoll).Count == 0,
				"A blocked one-shot slot must stay consumed.");
		}

		var lockedEvent = reservations[0];
		var snapshot = new GameEventSchedule(
			slots: Array.Empty<GameEventSlot>(),
			fixedEvents: reservations
		);
		reservations.Clear();
		Check(snapshot.IsReserved(270f) && snapshot.IsReserved(330f),
			"Mutating the caller's fixed-event list must not remove reservations.");
		Check(!snapshot.IsReserved(269f) && !snapshot.IsReserved(331f),
			"Only start times inside the reservation are locked, not existing event lifetimes.");

		var pointLock = new GameEventSchedule(
			slots: Array.Empty<GameEventSlot>(),
			fixedEvents: new[] { new GameFixedEvent { Kind = GameEventKind.Dropship, StartAtSeconds = 10f } }
		);
		Check(pointLock.IsReserved(10f) && !pointLock.IsReserved(9.99f) && !pointLock.IsReserved(10.01f),
			"Zero padding must reserve only the exact timestamp, for any executable event kind.");

		var recurring = new GameEventSchedule(
			slots: new[]
			{
				new GameEventSlot
				{
					FirstRollSeconds = 270f,
					RepeatIntervalSeconds = 30f,
					Rarities = new[] { new RarityBucket(id: GameRarity.Rare, chance: 1f) }
				}
			},
			fixedEvents: new[] { lockedEvent }
		);
		var catchUp = recurring.Advance(elapsedSeconds: 360f, random: () => 0f);
		Check(catchUp.Count == 2 && catchUp[1].Seconds == 360f && recurring.NextRollSeconds == 390f,
			"Catch-up must skip every locked window and preserve the recurring cadence after the lock.");
	}

	internal static void InvalidFixedEvents()
	{
		foreach (var fixedEvent in new[]
		{
			null,
			new GameFixedEvent { Kind = GameEventKind.None },
			new GameFixedEvent { Kind = (GameEventKind)99 },
			new GameFixedEvent { Kind = GameEventKind.Boss, StartAtSeconds = -1f },
			new GameFixedEvent { Kind = GameEventKind.Boss, StartAtSeconds = float.NaN },
			new GameFixedEvent { Kind = GameEventKind.Boss, StartAtSeconds = float.PositiveInfinity },
			new GameFixedEvent { Kind = GameEventKind.Boss, PaddingBeforeSeconds = -1f },
			new GameFixedEvent { Kind = GameEventKind.Boss, PaddingBeforeSeconds = float.NaN },
			new GameFixedEvent { Kind = GameEventKind.Boss, PaddingBeforeSeconds = float.PositiveInfinity },
			new GameFixedEvent { Kind = GameEventKind.Boss, PaddingAfterSeconds = -1f },
			new GameFixedEvent { Kind = GameEventKind.Boss, PaddingAfterSeconds = float.NaN },
			new GameFixedEvent { Kind = GameEventKind.Boss, PaddingAfterSeconds = float.PositiveInfinity },
			new GameFixedEvent { Kind = GameEventKind.Boss, StartAtSeconds = float.MaxValue, PaddingAfterSeconds = float.MaxValue }
		})
		{
			Throws<ArgumentException>(() => new GameEventSchedule(fixedEvents: new[] { fixedEvent }));
		}

		foreach (var seconds in new[] { 270f, 300f, 330f })
		{
			Throws<ArgumentException>(() => new GameEventSchedule(fixedEvents: new[]
			{
				new GameFixedEvent
				{
					Kind = GameEventKind.Boss,
					StartAtSeconds = 300f,
					PaddingBeforeSeconds = 30f,
					PaddingAfterSeconds = 30f
				},
				new GameFixedEvent { Kind = GameEventKind.Dropship, StartAtSeconds = seconds }
			}));
		}

		var schedule = new GameEventSchedule();
		foreach (var seconds in new[] { -1f, float.NaN, float.PositiveInfinity })
		{
			Throws<ArgumentOutOfRangeException>(() => schedule.IsReserved(seconds));
		}
		Throws<ArgumentException>(() => GameEventCatalog.Roll(
			rarities: new[] { new RarityBucket(id: GameRarity.Legendary, chance: 1f) },
			random: UnexpectedRoll
		));
	}

	private static GameEventSchedule RandomSchedule(IReadOnlyList<GameEventSlot> slots = null)
	{
		return new GameEventSchedule(slots: slots, fixedEvents: Array.Empty<GameFixedEvent>());
	}

	private static GameEventDefinition Roll(
		float rarityRoll,
		float itemRoll,
		IReadOnlyList<RarityBucket> rarities = null,
		GameEventCategory category = GameEventCategory.Gameplay
	)
	{
		var rolls = new Queue<float>(new[] { rarityRoll, itemRoll });
		var buckets = rarities ?? GameEventSchedule.DefaultSlots[0].Rarities;
		var definition = GameEventCatalog.Roll(
			rarities: buckets,
			random: () => rolls.Dequeue(),
			category: category
		);
		Check(rolls.Count == 0, "Each catalog draw must consume exactly two independent rolls.");
		return definition;
	}

	private static float UnexpectedRoll()
	{
		throw new Exception("No random roll was expected.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new Exception(message);
		}
	}

	private static void Throws<T>(Action action) where T : Exception
	{
		try
		{
			action();
		}
		catch (T)
		{
			return;
		}
		throw new Exception($"Expected {typeof(T).Name}.");
	}

	private sealed class TestWorld : IGameEventWorld
	{
		public int Attempts { get; private set; }
		public bool Success { get; set; }
		public GameEventKind LastKind { get; private set; }

		public bool TryStartEvent(GameEventKind kind)
		{
			Check(kind is GameEventKind.Dropship or GameEventKind.WeaponAirdrop or GameEventKind.Boss
				or GameEventKind.ThickFog or GameEventKind.RescueSurvivor
				or GameEventKind.Rain or GameEventKind.Wind or GameEventKind.Snow or GameEventKind.Overcast,
				"Only executable event kinds may reach the world dispatcher.");
			LastKind = kind;
			Attempts++;
			return Success;
		}
	}
}

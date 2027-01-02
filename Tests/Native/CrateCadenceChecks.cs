if (!Game.IsPlaying || !Networking.IsHost || Game.ActiveScene?.Name != "game")
{
	throw new InvalidOperationException("Run in the owned editor's playing game scene as host.");
}

var scene = Game.ActiveScene;
var spawner = scene.GetAllObjects(true).Select(obj => obj.GetComponent<GameCrateSpawner>(includeDisabled: true))
	.Single(component => component.IsValid());
var manager = scene.GetAllComponents<GameManager>().Single();
if (!manager.TimelineReady)
{
	throw new InvalidOperationException("Wait for the owned runtime's host round to initialize.");
}

var passed = new List<string>();
var arrivals = new List<float>();
var seen = new HashSet<Guid>();
var originalInterval = spawner.DeliveryInterval;
var originalDelay = spawner.RespawnDelay;
var originalInitial = spawner.InitialCrates;
var originalEnding = manager.ShouldEndWhenAllDead;
var startedAt = Time.Now;

void Check(bool condition, string message)
{
	if (!condition)
	{
		throw new InvalidOperationException(message);
	}
}

GameSupplyCrate[] Crates()
{
	return scene.GetAllComponents<GameSupplyCrate>().Where(crate => crate.Kind == GameCrateKind.Supply).ToArray();
}

async Task ObserveUntil(float deadline)
{
	while (Time.Now < deadline)
	{
		cancellationToken.ThrowIfCancellationRequested();
		foreach (var crate in Crates())
		{
			if (seen.Add(crate.Id))
			{
				arrivals.Add(Time.Now - startedAt);
			}
		}
		await Task.Delay(millisecondsDelay: 20, cancellationToken: cancellationToken);
	}
}

async Task Restart()
{
	manager.Round.State = GameState.Ended;
	await Task.Delay(millisecondsDelay: 150, cancellationToken: cancellationToken);
	Check(Crates().Length == 0, "Round end must clear airborne and landed deliveries.");
	await Task.Delay(millisecondsDelay: 250, cancellationToken: cancellationToken);
	Check(Crates().Length == 0, "Ended rounds must not replenish.");
	manager.Round.RoundId = Guid.NewGuid();
	manager.Round.State = GameState.InProgress;
}

try
{
	Check(originalInitial == 2 && originalInterval == 10f && originalDelay == 10f, "Run the default-tuning startup phase without overrides.");
	manager.ShouldEndWhenAllDead = false;
	spawner.Enabled = true;
	await Restart();
	startedAt = Time.Now;
	var discoveryDeadline = Time.Now + 30f;
	while (Crates().Length == 0)
	{
		Check(Time.Now < discoveryDeadline, "Production navigation/placement must deliver initial crates within 30 seconds.");
		await ObserveUntil(Time.Now + 0.02f);
	}

	var firstAt = Time.Now;
	await ObserveUntil(firstAt + 0.25f);
	Check(Crates().Length == 2, "Exactly two real supply deliveries may occupy slots initially, including airborne crates.");
	Check(Crates().All(crate => !crate.IsLanded), "Normal map startup must use the real airborne delivery path.");
	await ObserveUntil(firstAt + 9.75f);
	Check(Crates().Length == 2, "No third delivery before the default ten-second cadence.");
	await ObserveUntil(firstAt + 10.5f);
	Check(Crates().Length == 3, "Exactly one later delivery must arrive at the first cadence boundary.");
	await ObserveUntil(firstAt + 20.5f);
	Check(Crates().Length == 4, "Exactly one additional delivery must arrive at the second cadence boundary.");
	Check(arrivals.Count == 4 && arrivals[2] - arrivals[1] >= 9.9f && arrivals[3] - arrivals[2] >= 9.9f,
		"Measured real spawn times must remain ten seconds apart after the initial pair.");
	passed.Add("default startup: 2 initial, 2 through 9.75s, 3 by 10.5s, 4 by 20.5s; measured arrivals recorded");

	// Shorter runtime-only tuning covers the existing map-sized cap without an eight-minute wait.
	spawner.DeliveryInterval = 0.1f;
	await Restart();
	var fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var coverageField = typeof(GameCrateSpawner).GetField("_coverage", fields);
	var deadline = Time.Now + 30f;
	var targetCount = 0;
	while (Time.Now < deadline)
	{
		var coverage = coverageField.GetValue(spawner);
		if (coverage != null && (bool)coverage.GetType().GetProperty("IsComplete", fields).GetValue(coverage))
		{
			var countMethod = coverage.GetType().GetMethod("GetCrateCount", fields);
			targetCount = (int)countMethod.Invoke(obj: coverage, parameters: new object[] { spawner.MaxCrates, spawner.SpawnRadius });
			if (Crates().Length == targetCount)
			{
				break;
			}
		}
		await Task.Delay(millisecondsDelay: 20, cancellationToken: cancellationToken);
	}
	Check(targetCount >= spawner.MaxCrates && targetCount <= 50 && Crates().Length == targetCount,
		"Production placement must fill the unchanged navigation-derived desired cap, counting in-flight deliveries.");
	await Task.Delay(millisecondsDelay: 500, cancellationToken: cancellationToken);
	Check(Crates().Length == targetCount, "Landing and updates at cap must never duplicate deliveries.");
	passed.Add($"actual map cap {targetCount} reached and retained; airborne reservations included");

	var broken = Crates().Where(crate => crate.IsLanded).Take(2).ToArray();
	Check(broken.Length == 2, "Two landed real crates are required for normal break/replenishment.");
	var brokenAt = Time.Now;
	foreach (var crate in broken)
	{
		crate.TakeDamage(amount: 100f);
	}
	await Task.Delay(millisecondsDelay: 50, cancellationToken: cancellationToken);
	Check(Crates().Length == targetCount - 2, "Normal lethal damage must remove exactly two crates.");
	var loot = scene.GetAllComponents<GameLootPickup>().ToArray();
	Check(loot.Length >= 2, "Breaking supply crates must retain their normal loot path.");
	await ObserveUntil(brokenAt + 9.75f);
	Check(Crates().Length == targetCount - 2, "No replenishment before the unchanged ten-second break delay.");
	await ObserveUntil(brokenAt + 10.75f);
	Check(Crates().Length == targetCount, "Both broken slots must replenish after the original delay, on separate cadence ticks.");
	Check(arrivals[^1] - arrivals[^2] >= 0.09f, "Measured replacement arrivals must be separated by the runtime-only 0.1s cadence.");
	Check(loot.Any(pickup => pickup.IsValid()), "Replenishment must not wait for loot collection.");
	passed.Add("two real lethal breaks preserve loot and 10s respawn eligibility; replacements stagger and do not wait for collection");

	spawner.DeliveryInterval = 1f;
	spawner.RespawnDelay = 0.1f;
	var hitchVictims = Crates().Where(crate => crate.IsLanded).Take(3).ToArray();
	Check(hitchVictims.Length == 3, "Three landed crates are required for the hitch regression.");
	foreach (var crate in hitchVictims)
	{
		crate.GameObject.Destroy();
	}
	await Task.Delay(millisecondsDelay: 50, cancellationToken: cancellationToken);
	System.Threading.Thread.Sleep(millisecondsTimeout: 1500);
	await Task.Delay(millisecondsDelay: 20, cancellationToken: cancellationToken);
	var afterHitch = Crates().Length;
	Check(afterHitch <= targetCount - 2, "A real host frame hitch must not catch up multiple missing slots in one update.");
	var settledAt = Time.Now;
	await ObserveUntil(settledAt + 0.75f);
	Check(Crates().Length == afterHitch, "The next delivery must wait a full new interval after the hitch, not use overdue timestamps.");
	passed.Add("real 1.5s main-thread hitch: at most one replacement, no accumulated fill burst");

	spawner.DeliveryInterval = 10f;
	spawner.RespawnDelay = originalDelay;
	await Restart();
	deadline = Time.Now + 30f;
	while (Crates().Length == 0)
	{
		Check(Time.Now < deadline, "Restart must produce a fresh limited initial batch.");
		await Task.Delay(millisecondsDelay: 20, cancellationToken: cancellationToken);
	}
	await ObserveUntil(Time.Now + 0.25f);
	Check(Crates().Length == 2, "Restart cannot inherit old slots, overdue replacement timers or initial-budget exhaustion.");
	await ObserveUntil(Time.Now + 1f);
	Check(Crates().Length == 2, "Restart cannot replay previous round deliveries.");
	passed.Add("same-component ended/new-round reset clears slots/timers and delivers only a fresh pair");

	var previousIds = Crates().Select(crate => crate.Id).ToHashSet();
	manager.Round.RoundId = Guid.NewGuid();
	await ObserveUntil(Time.Now + 1f);
	var fresh = Crates();
	Check(fresh.Length == 2 && fresh.All(crate => !previousIds.Contains(crate.Id)),
		"A changed round identity without an intervening ended update must replace old deliveries with a fresh pair.");
	await ObserveUntil(Time.Now + 1f);
	Check(Crates().Length == 2, "Direct round identity reset cannot adopt destroyed old crates or replay old timers.");
	passed.Add("direct in-progress round identity replacement clears old deliveries before initializing new slots");
	return new { Passed = passed, DefaultArrivalSeconds = arrivals.Take(4).ToArray(), ActualMapCap = targetCount };
}
finally
{
	manager.Round.State = GameState.Ended;
	spawner.DeliveryInterval = originalInterval;
	spawner.RespawnDelay = originalDelay;
	spawner.InitialCrates = originalInitial;
	manager.ShouldEndWhenAllDead = originalEnding;
}

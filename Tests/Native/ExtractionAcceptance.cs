// run_csharp method body: run only in an owned editor playing scenes/game.scene in Extraction.
// This fixture resets the round, positions characters and disables ordinary spawns; it is not manual play.
void Check(bool condition, string message)
{
	if (!condition)
	{
		throw new InvalidOperationException(message);
	}
}

Game.ActiveScene.GetAllComponents<GameManager>().First().StartNewGame();
await Task.Delay(millisecondsDelay: 500, cancellationToken: cancellationToken);
var scene = Game.ActiveScene;
var manager = scene.GetAllComponents<GameManager>().First();
var player = scene.GetAllComponents<GamePlayer>().First();
Check(manager.Mode == GameMode.Extraction, "Select Extraction before running this fixture.");
if (!player.GodMode)
{
	player.DebugToggleGodMode();
}

foreach (var spawner in scene.GetAllComponents<GameEnemySpawner>())
{
	spawner.Enabled = false;
}

foreach (var enemy in scene.GetAllComponents<GameEnemy>().ToList())
{
	enemy.GameObject.Destroy();
}

var extraction = manager.Extraction;
Check(extraction.RelayWorkSeconds == 8f && extraction.PickupArrivalSeconds == 45f
	&& extraction.BoardingWindowSeconds == 25f, "Acceptance must use production timing defaults.");
for (var attempt = 0; attempt < 40 && scene.GetAllComponents<GameSurvivor>().Count() < 3; attempt++)
{
	await Task.Delay(millisecondsDelay: 500, cancellationToken: cancellationToken);
}

var survivors = scene.GetAllComponents<GameSurvivor>().ToList();
Check(extraction.ObjectivesPlaced && survivors.Count == 3 && extraction.RequiredRescuedSurvivors == 2,
	"A solo round must place two required rescues and one optional extra.");
Check((extraction.RelayPosition - extraction.RoundStartPosition).WithZ(0f).Length >= 900f
	&& (extraction.LandingPosition - extraction.RelayPosition).WithZ(0f).Length >= 900f,
	"Actual relay and pickup travel must meet their configured distances.");
foreach (var survivor in survivors)
{
	var ground = scene.Trace.FromTo(
		from: survivor.WorldPosition + Vector3.Up * 80f,
		to: survivor.WorldPosition - Vector3.Up * 160f
	).IgnoreGameObjectHierarchy(survivor.GameObject).IgnoreDynamic().Run();
	Check(ground.Hit && MathF.Abs(survivor.WorldPosition.z - ground.EndPosition.z) < 5f,
		"Physics/nav feet must rest on real terrain.");
	Check(survivor.Controller.Renderer.Bounds.Mins.z >= ground.EndPosition.z - 2f,
		"The actual animated resting mesh must not be buried.");
	Check((survivor.WorldPosition - extraction.RoundStartPosition).WithZ(0f).Length >= 900f
		&& (survivor.WorldPosition - extraction.RelayPosition).WithZ(0f).Length >= 600f
		&& (survivor.WorldPosition - extraction.LandingPosition).WithZ(0f).Length >= 600f,
		"Actual rescue sites must meet every configured separation.");
}

for (var i = 0; i < survivors.Count; i++)
{
	for (var j = i + 1; j < survivors.Count; j++)
	{
		Check((survivors[i].WorldPosition - survivors[j].WorldPosition).WithZ(0f).Length >= 600f,
			"Rescue sites must be separated from each other.");
	}
}

Check(!scene.GetAllObjects(true).Any(obj => obj.Name == "Pickup boarding perimeter" && obj.Enabled),
	"Pickup geometry must stay hidden before the call.");
foreach (var survivor in survivors.Take(2))
{
	player.WorldPosition = survivor.WorldPosition + Vector3.Left * 50f;
	player.RescueSurvivor(survivor);
	await Task.Delay(millisecondsDelay: 200, cancellationToken: cancellationToken);
	Check(survivor.IsRecruited && survivor.Controller.Renderer.LocalPosition.z == 0f,
		"Owner-authorized rescue must restore the standing model origin.");
}

await Task.Delay(millisecondsDelay: 200, cancellationToken: cancellationToken);
Check(extraction.Phase == ExtractionPhase.Relay, "Two living rescues must enable relay repair.");
player.WorldPosition = extraction.RelayPosition + Vector3.Forward * 70f;
var collision = scene.Trace.FromTo(
	from: extraction.RelayPosition + Vector3.Forward * 30f + Vector3.Up * 28f,
	to: extraction.RelayPosition - Vector3.Forward * 30f + Vector3.Up * 28f
).IgnoreGameObjectHierarchy(player.GameObject).IgnoreDynamic().Run();
Check(collision.Hit && collision.GameObject.Name == "Radio relay collision",
	"The static radio's case must collide, without tracing through unrelated surrounding props.");
Check(extraction.CanInteract(player), "The radio must remain usable through its own collider.");
for (var i = 0; i < 25; i++)
{
	extraction.Interact(player: player, pressed: false);
	await Task.Delay(millisecondsDelay: 150, cancellationToken: cancellationToken);
}

var retained = extraction.RelayProgress;
player.WorldPosition += Vector3.Forward * 200f;
await Task.Delay(millisecondsDelay: 500, cancellationToken: cancellationToken);
Check(extraction.RelayProgress >= retained && extraction.RelayProgress < retained + 0.06f,
	"Leaving repair range must retain work and stop progress after the heartbeat expires.");
player.WorldPosition = extraction.RelayPosition + Vector3.Forward * 70f;
for (var i = 0; i < 50 && extraction.Phase == ExtractionPhase.Relay; i++)
{
	extraction.Interact(player: player, pressed: false);
	await Task.Delay(millisecondsDelay: 150, cancellationToken: cancellationToken);
}

Check(extraction.Phase == ExtractionPhase.Ready && extraction.RelayProgress == 1f, "Eight-second repair must complete.");
var lost = survivors[0];
lost.TakeDamage(amount: 1000f, bypassArmor: true);
await Task.Delay(millisecondsDelay: 300, cancellationToken: cancellationToken);
Check(extraction.Phase == ExtractionPhase.Rescue && extraction.RelayProgress == 1f,
	"A pre-call loss must reopen rescue without discarding repair work.");
for (var attempt = 0; attempt < 20 && extraction.TotalSurvivors < 4; attempt++)
{
	await Task.Delay(millisecondsDelay: 500, cancellationToken: cancellationToken);
}

Check(extraction.TotalSurvivors >= 4, "A pre-call loss must offer a replacement through the existing event factory.");
foreach (var survivor in scene.GetAllComponents<GameSurvivor>().Where(s => !s.IsRecruited).ToList())
{
	player.WorldPosition = survivor.WorldPosition + Vector3.Left * 50f;
	player.RescueSurvivor(survivor);
	await Task.Delay(millisecondsDelay: 200, cancellationToken: cancellationToken);
}

Check(extraction.RescuedFollowers >= 3 && extraction.Phase == ExtractionPhase.Ready,
	"Optional extra rescues must be accepted while preserving the fixed requirement.");
player.WorldPosition = extraction.RelayPosition + Vector3.Forward * 70f;
extraction.Interact(player: player, pressed: true);
await Task.Delay(millisecondsDelay: 200, cancellationToken: cancellationToken);
Check(extraction.Phase == ExtractionPhase.Inbound && extraction.SecondsRemaining > 44f,
	"An explicit call must start the full 45-second arrival.");
foreach (var survivor in scene.GetAllComponents<GameSurvivor>().Where(s => s.IsRecruited).Take(2).ToList())
{
	survivor.TakeDamage(amount: 1000f, bypassArmor: true);
}

await Task.Delay(millisecondsDelay: 200, cancellationToken: cancellationToken);
Check(extraction.Phase == ExtractionPhase.Inbound && extraction.RescuedFollowers == 1,
	"Losses below the requirement after commitment must not cancel transport.");
await Task.Delay(millisecondsDelay: (int)((extraction.SecondsRemaining + 0.15f) * 1000f), cancellationToken: cancellationToken);
Check(extraction.Phase == ExtractionPhase.Boarding && extraction.SecondsRemaining > 24f,
	"Landing must start the full 25-second team window.");
player.WorldPosition = extraction.LandingPosition + Vector3.Left * 120f;
var passenger = scene.GetAllComponents<GameSurvivor>().First(s => s.IsRecruited);
passenger.WorldPosition = extraction.LandingPosition + Vector3.Left * 100f;
extraction.Interact(player: player, pressed: true);
await Task.Delay(millisecondsDelay: 300, cancellationToken: cancellationToken);
if (player.GodMode)
{
	player.DebugToggleGodMode();
}

var health = player.Health;
var passengerHealth = passenger.Health;
player.TakeDamage(amount: 1000f, bypassArmor: true);
passenger.TakeDamage(amount: 1000f, bypassArmor: true);
Check(player.IsInExtractionTransport && passenger.IsPickupBoarded
	&& player.Health == health && passenger.Health == passengerHealth
	&& !player.CanBeTargetedByEnemies && !passenger.CanBeTargetedByEnemies,
	"Actual cabin passengers must be protected without debug god mode.");
Check(!player.Controller.Enabled && !player.Controller.Body.MotionEnabled && !player.Controller.ColliderObject.Enabled
	&& (player.WorldPosition - extraction.PlayerCabinPosition(player)).Length < 2f,
	"Boarding must suspend movement/collision and physically place the player in the cabin.");
Check(extraction.ExtractedSurvivors == 0, "Boarding cannot prematurely consume a survivor.");
extraction.Interact(player: player, pressed: true);
await Task.Delay(millisecondsDelay: 250, cancellationToken: cancellationToken);
Check(!player.IsInExtractionTransport && !passenger.IsPickupBoarded && player.Controller.Enabled
	&& player.Controller.Body.MotionEnabled && player.Controller.ColliderObject.Enabled && player.CanTakeDamage,
	"Exit must restore player combat and survivor following.");
player.TakeDamage(amount: 1f, bypassArmor: true);
Check(player.Health < health, "An exited player must be damageable.");
extraction.Interact(player: player, pressed: true);
passenger.WorldPosition = extraction.LandingPosition + Vector3.Left * 100f;
await Task.Delay(millisecondsDelay: 250, cancellationToken: cancellationToken);
Check(player.IsInExtractionTransport && passenger.IsPickupBoarded && extraction.SecondsRemaining > 20f,
	"Reboarding must preserve the remaining team window.");
var guns = scene.GetAllComponents<GameExtractionDoorGun>().ToList();
Check(guns.Count == 2, "Both host-owned door guns must exist.");
var enemySpawner = scene.GetAllObjects(true).Select(obj => obj.GetComponent<GameEnemySpawner>(true))
	.First(spawner => spawner.IsValid());
var target = enemySpawner.SpawnReinforcement(
	position: extraction.LandingPosition + Vector3.Forward * 230f,
	prefab: enemySpawner.EnemyPrefab
);
Check(target.IsValid(), "The native gunner target must spawn through the existing enemy pipeline.");
await Task.Delay(millisecondsDelay: 3500, cancellationToken: cancellationToken);
Check(!target.IsValid() || target.Health < target.MaxHealth, "Door guns must damage a real enemy.");
Check(player.Health == health - 1f && passenger.Health == passengerHealth,
	"Allied gunner projectiles must not damage cabin passengers.");
await Task.Delay(millisecondsDelay: (int)((extraction.SecondsRemaining + 0.3f) * 1000f), cancellationToken: cancellationToken);
Check(extraction.Phase == ExtractionPhase.Departed && extraction.ExtractedPlayers == 1
	&& extraction.ExtractedSurvivors == 1 && extraction.Outcome == ExtractionOutcome.Partial,
	"Departure must atomically commit the truthful player/survivor manifest.");
Check(!passenger.TryExtract(expectedLeader: player) && extraction.ExtractedSurvivors == 1,
	"Repeated extraction of a consumed survivor must not double count.");
return new
{
	NativeAcceptance = "PASS",
	ProductionTimings = "8s repair / 45s arrival / 25s boarding",
	extraction.RequiredRescuedSurvivors,
	extraction.TotalSurvivors,
	extraction.ExtractedSurvivors,
	extraction.ExtractedPlayers,
	extraction.Outcome
};

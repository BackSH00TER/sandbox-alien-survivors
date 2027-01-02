if (!Game.IsPlaying || !Networking.IsHost)
{
	throw new InvalidOperationException("Run in the owned isolated Trello187 native host.");
}

var scene = Game.ActiveScene;
var manager = scene.GetAllComponents<GameManager>().First();
manager.ShouldEndWhenAllDead = false;
manager.Round.State = GameState.InProgress;
var spawner = scene.GetAllComponents<GameEnemySpawner>().First();
spawner.SpawnInterval = 60f;
spawner.MinimumSpawnInterval = 60f;
var player = scene.GetAllComponents<GamePlayer>().First();
if (player.IsDead)
{
	Check(player.Revive(player.MaxHealth), "Native player must revive for spawn validity checks.");
}
player.Controller.UseInputControls = false;
var ground = scene.Trace.FromTo(
	from: spawner.WorldPosition + Vector3.Up * 64f,
	to: spawner.WorldPosition - Vector3.Up * 2000f
).IgnoreGameObjectHierarchy(player.GameObject).IgnoreDynamic().Run();
Check(ground.Hit, "Native test requires real map ground.");
player.WorldPosition = ground.EndPosition;
player.Controller.Body.MotionEnabled = false;
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
typeof(GameEnemySpawner).GetField("_spawnRound", flags).SetValue(spawner, manager.Round);
var spawn = typeof(GameEnemySpawner).GetMethod(
	name: "SpawnEnemy",
	bindingAttr: flags,
	types: new[] { typeof(bool) }
);
Clear();
await Task.Delay(100, cancellationToken);
spawner.MaxEnemies = 4;
var passengers = new List<GameEnemy>();
for (var index = 0; index < 4; index++)
{
	var enemy = (GameEnemy)spawn.Invoke(spawner, new object[] { false });
	Check(enemy.IsValid(), $"Due spawn {index} failed with {scene.GetAllComponents<GameEnemy>().Count()} enemies.");
	passengers.Add(enemy);
	await Task.Delay(330, cancellationToken);
}

var transport = passengers[0].ArrivalTransport;
Check(transport.IsValid() && transport.Passengers.Count == 4,
	"Four native due spawns must share exactly one UFO.");
Check(passengers.All(enemy => enemy.ArrivalTransport == transport),
	"Passengers must reference the same replicated identity.");
Check(scene.GetAllComponents<GameEnemyTransport>().Count() == 1,
	"Native group must not create four independent UFOs.");
Check(!spawner.CanSpawnRegularEnemy(), "Hidden and descending passengers must fill the cap.");
Check(spawn.Invoke(spawner, new object[] { false }) == null,
	"At capacity, a due spawn must be skipped rather than queued.");
Check(spawner.SpawnReinforcement(transport.LandingPosition) == null,
	"Special reinforcements must share in-flight cap accounting.");
for (var index = 1; index < passengers.Count; index++)
{
	var gap = passengers[index].ArrivalStartTime - passengers[index - 1].ArrivalStartTime
		- passengers[index - 1].SpawnDuration;
	Check(MathF.Abs(gap - 0.25f) < 0.03f, "Native beams must retain the quarter-second gap.");
}

var waitingModelsField = typeof(GameEnemy).GetField("_waitingRenderers", flags);
var waitingModels = (List<ModelRenderer>)waitingModelsField.GetValue(passengers[1]);
waitingModels.Clear();
await Task.Delay(1300, cancellationToken);
Check(passengers[1].GetComponentsInChildren<ModelRenderer>().Any(renderer => renderer.Active),
	"The next passenger must restore its hidden model even when local waiting references are reconstructed.");
transport.GameObject.Destroy();
await Task.Delay(100, cancellationToken);
Check(passengers.All(enemy => enemy.IsValid()),
	"Destroying a visual transport must not consume or spawn another enemy.");
Check(scene.GetAllComponents<GameEnemy>().Count() == 4,
	"Transport loss must retain exactly four consumed spawns.");
Clear();
await Task.Delay(100, cancellationToken);
typeof(GameEnemySpawner).GetField("_transport", flags).SetValue(spawner, null);
var cancelled = (GameEnemy)spawn.Invoke(spawner, new object[] { false });
Check(cancelled.IsValid(), "Cancellation test requires a real scheduled passenger.");
manager.Round.State = GameState.Ended;
await Task.Delay(150, cancellationToken);
Check(!cancelled.IsValid() && !scene.GetAllComponents<GameEnemyTransport>().Any(),
	"Round end must cancel pending passengers and remove the UFO.");
manager.Round.State = GameState.InProgress;
typeof(GameEnemySpawner).GetField("_transport", flags).SetValue(spawner, null);
var restarted = (GameEnemy)spawn.Invoke(spawner, new object[] { false });
Check(restarted.IsValid() && restarted.ArrivalTransport.Passengers.Count == 1,
	"Restart must begin a fresh group without old passenger replay.");
var restartingTransport = restarted.ArrivalTransport;
var replacementObject = new GameObject(
	parent: manager.GameObject,
	enabled: true,
	name: "Trello187 replacement round"
);
replacementObject.AddComponent<GameRoundState>();
manager.Round.GameObject.Destroy();
await Task.Delay(150, cancellationToken);
Check(!restarted.IsValid() && !restartingTransport.IsValid(),
	"Replacing round state must cancel the old delivery exactly once.");
Clear();
await Task.Delay(100, cancellationToken);
typeof(GameEnemySpawner).GetField("_transport", flags).SetValue(spawner, null);
for (var index = 0; index < 4; index++)
{
	var enemy = (GameEnemy)spawn.Invoke(spawner, new object[] { false });
	Check(enemy.IsValid(), "Same-frame reservations must accept available cap slots.");
}
Check(!spawner.CanSpawnRegularEnemy() && spawn.Invoke(spawner, new object[] { false }) == null,
	"Enemies awaiting OnStart must reserve cap slots in the same frame.");
Clear();
await Task.Delay(100, cancellationToken);
typeof(GameEnemySpawner).GetField("_transport", flags).SetValue(spawner, null);
spawner.ExplodingEnemyChance = 100f;
var exploder = (GameEnemy)spawn.Invoke(spawner, new object[] { false });
Check(exploder.IsValid() && exploder.Kind == GameEnemyKind.Exploding,
	"Grouping must retain the selected special species.");
var boss = spawner.SpawnBoss();
Check(boss.IsValid() && boss.Kind == GameEnemyKind.Boss && !boss.ArrivalTransport.IsValid(),
	"Bosses must retain their separate transport mechanics.");
var explodingPrefab = spawner.ExplodingEnemyPrefab;
spawner.ExplodingEnemyPrefab = null;
var countBeforeFailure = exploder.ArrivalTransport.Passengers.Count;
Check(spawn.Invoke(spawner, new object[] { false }) == null
	&& exploder.ArrivalTransport.Passengers.Count == countBeforeFailure,
	"A failed prefab spawn must not add a phantom passenger.");
spawner.ExplodingEnemyPrefab = explodingPrefab;
var recovered = (GameEnemy)spawn.Invoke(spawner, new object[] { false });
Check(recovered.IsValid() && exploder.ArrivalTransport.Passengers.Count == countBeforeFailure + 1,
	"The next due spawn must recover exactly once without replaying the failed spawn.");
spawner.Enabled = false;
await Task.Delay(150, cancellationToken);
Check(!exploder.IsValid() && !recovered.IsValid(), "Disabling the source must cancel pending deliveries.");
spawner.Enabled = true;
Clear();
var beamVisual = TractorBeamVisual.Create(
	scene: scene,
	height: 380f,
	diameter: 130f
);
await Task.Delay(100, cancellationToken);
var beamRendererField = typeof(TractorBeamVisual).GetField("_beam", flags);
var beamRenderer = (ModelRenderer)beamRendererField.GetValue(beamVisual);
var renderBeam = typeof(TractorBeamVisual).GetMethod("OnPreRender", flags);
foreach (var progress in new[] { 0f, 0.5f, 0.95f, 1f })
{
	beamVisual.Refresh(
		groundPosition: ground.EndPosition,
		progress: progress,
		keepShip: true,
		keepBeam: true
	);
	renderBeam.Invoke(beamVisual, null);
	var strength = beamRenderer.SceneObject.Attributes.GetFloat("BeamStrength", 0f);
	Check(strength == 1f, "Shared delivery beam must stay fully lit at arrival boundaries and between passengers.");
}
beamVisual.Refresh(groundPosition: ground.EndPosition, progress: 1f);
renderBeam.Invoke(beamVisual, null);
Check(beamRenderer.SceneObject.Attributes.GetFloat("BeamStrength", 1f) == 0f,
	"Individual arrivals must retain their existing beam fade.");
beamVisual.Refresh(
	groundPosition: ground.EndPosition,
	progress: 1f,
	keepShip: true,
	keepBeam: true
);
beamVisual.Depart();
renderBeam.Invoke(beamVisual, null);
Check(beamRenderer.SceneObject.Attributes.GetFloat("BeamStrength", 1f) == 0f,
	"Shared beam must switch off when the UFO departs.");
beamVisual.GameObject.Destroy();
return new { Passed = true, Group = 4, BeamGap = 0.25f, CapIncludesHidden = true, SameFrameCap = true, TransportLoss = true, RoundEnd = true, Reset = true, Species = true, BossSeparate = true, FailureConsumption = true, SourceCancellation = true, ContinuousBeam = true };

void Clear()
{
	foreach (var enemy in scene.GetAllComponents<GameEnemy>().ToArray())
	{
		enemy.GameObject.Destroy();
	}

	foreach (var ship in scene.GetAllComponents<GameEnemyTransport>().ToArray())
	{
		ship.GameObject.Destroy();
	}
}

void Check(bool condition, string message)
{
	if (!condition)
	{
		throw new InvalidOperationException(message);
	}
}

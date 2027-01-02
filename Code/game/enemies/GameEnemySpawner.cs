using Sandbox;

public sealed class GameEnemySpawner : Component
{
	[Property, Group("Enemy Spawning"), Description("Prefab for ordinary melee enemies.")] public GameObject EnemyPrefab { get; set; }
	[Property, Group("Enemy Spawning")] public GameObject RangedEnemyPrefab { get; set; }
	[Property, Group("Enemy Spawning")] public GameObject ExplodingEnemyPrefab { get; set; }
	[Property, Group("Enemy Spawning")] public GameObject BossPrefab { get; set; }

	[Group("Enemy Spawning")][Property, Range(0.1f, 60f)] public float SpawnInterval { get; set; } = 3f;

	[Group("Enemy Spawning")][Property, Range(0.1f, 60f), Description("Spawn interval reached when the ramp completes.")] public float MinimumSpawnInterval { get; set; } = 0.6f;

	[Group("Enemy Spawning")][Property, Range(1f, 3600f), Description("Seconds of game time over which the spawn interval decreases from SpawnInterval to MinimumSpawnInterval.")] public float SpawnRampDuration { get; set; } = 60f;

	[Group("Enemy Spawning")][Property, Range(0f, 1000f), Description("Distance from this object within which the boss lands. Regular enemies use it only when no spot near a player is found.")] public float SpawnRadius { get; set; } = 400f;

	[Group("Enemy Spawning")][Property, Range(100f, 2000f), Description("Closest a regular enemy lands to any living player.")] public float MinimumPlayerDistance { get; set; } = 250f;

	[Group("Enemy Spawning")][Property, Range(100f, 2000f), Description("Farthest a regular enemy lands from the player it spawns around.")] public float MaximumPlayerDistance { get; set; } = 450f;

	[Property, Group("Enemy Spawning"), Range(1, 2000), Description("Maximum living regular enemies in the scene, including dropship reinforcements. Bosses and corpses do not count.")] public int MaxEnemies { get; set; } = 300;

	[Group("Enemy Spawning")][Property, Range(0f, 100f), Description("Percentage of spawns that explode after a short death fuse.")] public float ExplodingEnemyChance { get; set; } = 5f;

	[Group("Enemy Spawning")][Property, Range(0f, 100f), Description("Percentage of spawns that shoot projectiles. Exploders take priority if the total exceeds 100%.")] public float RangedEnemyChance { get; set; } = 5f;

	private const int PlayerSpawnAttempts = 12;

	private readonly System.Random _random = new();
	private float _spawnTimer;
	private bool _missingPrefabLogged;
	private bool _invalidSpawnSettingsLogged;
	private bool _invalidCapLogged;
	private float _elapsedSpawnTime;
	private GameEnemyTransport _transport;
	private GameRoundState _spawnRound;

	protected override void OnUpdate()
	{
		if (!Networking.IsHost)
		{
			return;
		}

		if (SpawnInterval <= 0f || MinimumSpawnInterval <= 0f
			|| MinimumSpawnInterval > SpawnInterval || SpawnRampDuration <= 0f
			|| MinimumPlayerDistance > MaximumPlayerDistance)
		{
			if (!_invalidSpawnSettingsLogged)
			{
				Log.Error("EnemySpawner requires positive spawn intervals, MinimumSpawnInterval no greater than SpawnInterval, a positive SpawnRampDuration, and MinimumPlayerDistance no greater than MaximumPlayerDistance.");
				_invalidSpawnSettingsLogged = true;
			}

			return;
		}

		_invalidSpawnSettingsLogged = false;

		var gameManager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		var round = gameManager.IsValid() ? gameManager.Round : null;
		if (_spawnRound != round)
		{
			_spawnRound = round;
			_spawnTimer = 0f;
			_elapsedSpawnTime = 0f;
			_transport = null;
		}
		if (gameManager != null && gameManager.State != GameState.InProgress)
		{
			return;
		}

		var elapsedSeconds = gameManager != null
			? gameManager.ElapsedSeconds
			: _elapsedSpawnTime += Time.Delta;
		var rampProgress = (elapsedSeconds / SpawnRampDuration).Clamp(0f, 1f);
		var currentSpawnInterval = SpawnInterval
			+ (MinimumSpawnInterval - SpawnInterval) * rampProgress;

		_spawnTimer += Time.Delta;
		if (_spawnTimer < currentSpawnInterval)
		{
			return;
		}

		_spawnTimer = 0f;
		SpawnEnemy();
	}

	private void SpawnEnemy()
	{
		SpawnEnemy(isBoss: false);
	}

	public GameEnemy SpawnBoss()
	{
		if (!Networking.IsHost)
		{
			Log.Error("Only the host can spawn the boss.");
			return null;
		}

		var boss = SpawnEnemy(isBoss: true);
		if (boss.IsValid())
		{
			// Defeating the boss ends the match, so it must outlive the host that spawned it.
			boss.GameObject.Network.SetOrphanedMode(NetworkOrphaned.Host);
		}

		return boss;
	}

	private GameEnemy SpawnEnemy(bool isBoss)
	{
		if (!isBoss && !CanSpawnRegularEnemy())
		{
			return null;
		}

		if (!isBoss && !_transport.IsValid())
		{
			_transport = Scene.GetAllComponents<GameEnemyTransport>()
				.FirstOrDefault(transport => transport.Spawner == this && transport.Round == _spawnRound && transport.CanAccept);
		}

		var spawnPosition = Vector3.Zero;
		var foundPlayerSpawn = !isBoss && _transport.IsValid() && _transport.CanAccept
			&& TryReuseLandingPosition(position: out spawnPosition);
		if (!foundPlayerSpawn)
		{
			foundPlayerSpawn = TryFindPositionNearPlayer(isBoss: isBoss, position: out spawnPosition);
			if (!isBoss)
			{
				_transport = null;
			}
		}
		if (!foundPlayerSpawn)
		{
			var distance = System.MathF.Max(0f, SpawnRadius) * System.MathF.Sqrt((float)_random.NextDouble());
			spawnPosition = WorldPosition + RandomDirection() * distance;
		}

		if (isBoss)
		{
			var ground = Scene.Trace.FromTo(
				from: spawnPosition + Vector3.Up * 64f,
				to: spawnPosition - Vector3.Up * 2000f
			).Run();
			if (!ground.Hit)
			{
				Log.Error("Cannot spawn boss without ground beneath its spawn position.");
				return null;
			}
			spawnPosition = ground.EndPosition;
		}

		var selectedPrefab = isBoss ? BossPrefab : SelectEnemyPrefab();
		return SpawnAt(
			spawnPosition: spawnPosition,
			prefab: selectedPrefab,
			groupArrival: !isBoss
		);
	}

	private bool TryReuseLandingPosition(out Vector3 position)
	{
		position = _transport.LandingPosition;
		if (!Scene.NavMesh.IsEnabled)
		{
			return false;
		}

		var players = Scene.GetAllComponents<GamePlayer>()
			.Where(player => player.Active && !player.IsDead).ToArray();
		var candidate = position;
		if (players.Any(player => player.WorldPosition.Distance(candidate) < MinimumPlayerDistance))
		{
			return false;
		}

		foreach (var player in players)
		{
			if (player.WorldPosition.Distance(position) > MaximumPlayerDistance)
			{
				continue;
			}

			var path = Scene.NavMesh.CalculatePath(new Sandbox.Navigation.CalculatePathRequest
			{
				Start = position,
				Target = player.WorldPosition
			});
			if (path.Status == Sandbox.Navigation.NavMeshPathStatus.Complete)
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Regular enemies surround a random living player, so running from the horde never leaves it behind.
	/// Only ground that can be walked to is used, which rules out roofs and anything outside the map.
	/// </summary>
	private bool TryFindPositionNearPlayer(bool isBoss, out Vector3 position)
	{
		position = default;
		if (isBoss || !Scene.NavMesh.IsEnabled)
		{
			return false;
		}

		var players = Scene.GetAllComponents<GamePlayer>()
			.Where(player => player.Active && !player.IsDead)
			.ToList();
		if (players.Count == 0)
		{
			return false;
		}

		var target = players[_random.Next(players.Count)];
		for (var attempt = 0; attempt < PlayerSpawnAttempts; attempt++)
		{
			var distanceRange = MaximumPlayerDistance - MinimumPlayerDistance;
			var distance = MinimumPlayerDistance + distanceRange * (float)_random.NextDouble();
			var candidate = target.WorldPosition + RandomDirection() * distance;
			var path = Scene.NavMesh.CalculatePath(new Sandbox.Navigation.CalculatePathRequest
			{
				Start = candidate,
				Target = target.WorldPosition
			});
			if (path.Status != Sandbox.Navigation.NavMeshPathStatus.Complete)
			{
				continue;
			}

			// The path starts at the walkable point nearest the candidate, which may itself be inside a house.
			var landingPosition = path.Points[0].Position;
			var isTooClose = players.Any(player => player.WorldPosition.Distance(landingPosition) < MinimumPlayerDistance);
			if (isTooClose)
			{
				continue;
			}

			position = landingPosition;
			return true;
		}

		return false;
	}

	private Vector3 RandomDirection()
	{
		var angle = (float)(_random.NextDouble() * System.MathF.PI * 2f);
		var x = System.MathF.Cos(angle);
		var y = System.MathF.Sin(angle);
		return new Vector3(
			x: x,
			y: y,
			z: 0f
		);
	}

	private GameObject SelectEnemyPrefab()
	{
		var variantRoll = _random.NextDouble() * 100f;
		var explodingChance = ExplodingEnemyChance.Clamp(0f, 100f);
		if (variantRoll < explodingChance)
		{
			return ExplodingEnemyPrefab;
		}

		if (variantRoll < explodingChance + RangedEnemyChance.Clamp(0f, 100f))
		{
			return RangedEnemyPrefab;
		}

		return EnemyPrefab;
	}

	public GameEnemy SpawnReinforcement(Vector3 position, GameObject prefab = null)
	{
		if (!Networking.IsHost)
		{
			Log.Error("Only the host can spawn dropship reinforcements.");
			return null;
		}

		if (!CanSpawnRegularEnemy())
		{
			return null;
		}

		var selectedPrefab = prefab ?? SelectEnemyPrefab();
		return SpawnAt(
			spawnPosition: position,
			prefab: selectedPrefab,
			fromDropship: true
		);
	}

	public bool CanSpawnRegularEnemy()
	{
		if (MaxEnemies < 1)
		{
			if (!_invalidCapLogged)
			{
				Log.Error("EnemySpawner requires a positive MaxEnemies cap.");
				_invalidCapLogged = true;
			}

			return false;
		}

		_invalidCapLogged = false;
		var liveEnemies = Scene.GetAllComponents<GameEnemy>()
			.Count(enemy => enemy.Active && (enemy.Health > 0f || enemy.SpawnInitializationPending)
				&& enemy.Kind != GameEnemyKind.Boss);
		return liveEnemies < MaxEnemies;
	}

	private GameEnemy SpawnAt(
		Vector3 spawnPosition,
		GameObject prefab,
		bool fromDropship = false,
		bool groupArrival = false
	)
	{
		if (!prefab.IsValid())
		{
			if (!_missingPrefabLogged)
			{
				Log.Error("EnemySpawner requires an assigned prefab for the selected enemy type.");
				_missingPrefabLogged = true;
			}

			return null;
		}

		_missingPrefabLogged = false;
		var cloneSettings = new CloneConfig
		{
			Transform = new Transform(spawnPosition),
			StartEnabled = false
		};
		var enemy = prefab.Clone(cloneSettings);
		var components = enemy.Components.GetAll<GameEnemy>(
			FindMode.InSelf | FindMode.Enabled | FindMode.Disabled
		).ToArray();
		if (components.Length != 1)
		{
			enemy.Destroy();
			Log.Error("Enemy prefabs require exactly one GameEnemy or derived enemy component on their root.");
			return null;
		}

		var component = components[0];
		if (fromDropship)
		{
			component.DescendOnSpawn = false;
		}

		enemy.Enabled = true;
		if (!component.TryPrepareArrival())
		{
			enemy.Destroy();
			return null;
		}

		GameEnemyTransport transport = null;
		if (groupArrival && component.DescendOnSpawn && !component.IsMiniboss && component.Kind != GameEnemyKind.Boss)
		{
			transport = _transport;
			if (!transport.IsValid())
			{
				var transportObject = new GameObject(enabled: true, name: "Enemy UFO Transport");
				transportObject.NetworkMode = NetworkMode.Object;
				transport = transportObject.AddComponent<GameEnemyTransport>();
				transport.Spawner = this;
				transport.Round = _spawnRound;
				transport.LandingPosition = component.ArrivalLandingPosition;
				transport.BeamHeight = component.SpawnHeight + 80f;
				transport.BeamDiameter = 130f * component.WorldScale.x;
				transport.EndTime = Time.Now;
				if (!transportObject.NetworkSpawn())
				{
					transportObject.Destroy();
					transport = null;
					Log.Error("Failed to network-spawn enemy UFO transport; enemy retains its individual arrival.");
				}
				else
				{
					transportObject.Network.SetOrphanedMode(NetworkOrphaned.Host);
				}
			}

			if (transport.IsValid())
			{
				component.ScheduleArrival(transport);
			}
		}

		if (!enemy.NetworkSpawn())
		{
			enemy.Destroy();
			if (transport.IsValid() && transport.Passengers.Count == 0)
			{
				transport.GameObject.Destroy();
			}
			Log.Error("Failed to network-spawn enemy.");
			return null;
		}

		if (transport.IsValid())
		{
			enemy.Network.SetOrphanedMode(NetworkOrphaned.Host);
			transport.Passengers.Add(component);
			transport.EndTime = component.ArrivalStartTime + System.MathF.Max(0.1f, component.SpawnDuration);
			_transport = transport;
		}

		return component;
	}
}

using Sandbox;
using Sandbox.Navigation;

public sealed class GameCrateSpawner : Component
{
	[Property, Range(1, 50), Description("Live crates in the reference spawn area. Larger connected maps scale this density up to 50.")] public int MaxCrates { get; set; } = 5;
	[Property, Range(0.1f, 120f), Description("Delay after a crate breaks, independent of when its loot is collected.")] public float RespawnDelay { get; set; } = 10f;
	[Property, Range(1, 50), Description("Supply crates delivered together when a fresh round's navigation is ready, limited by the existing live cap.")] public int InitialCrates { get; set; } = 2;
	[Property, Range(0.1f, 120f), Description("Minimum time between subsequent supply deliveries, including replacements. Missed deliveries do not accumulate.")] public float DeliveryInterval { get; set; } = 10f;
	[Property, Range(100f, 5000f), Description("Reference radius for crate density, not a placement boundary.")] public float SpawnRadius { get; set; } = 900f;
	[Property] public GameWeaponDefinition Rifle { get; set; }
	[Property] public GameWeaponDefinition Shotgun { get; set; }

	// Copied to each new crate; changing these settings does not alter crates already spawned.
	[Property, Group("Loot"), Description("Minimum items per crate, inclusive. Must be at least one.")] public int MinDrops { get; set; } = GameSupplyCrate.DefaultMinDrops;
	[Property, Group("Loot"), Description("Maximum items per crate, inclusive. Must be at least MinDrops. Each count is equally likely.")] public int MaxDrops { get; set; } = GameSupplyCrate.DefaultMaxDrops;

	[Property, Group("Flare Gun"), Range(0f, 1f), Description("Chance a broken crate drops a flare gun the moment someone dies.")] public float FlareBaseChance { get; set; } = 0.25f;
	[Property, Group("Flare Gun"), Range(0f, 0.2f), Description("Extra drop chance gained for every second the longest-dead player stays dead.")] public float FlareChanceGainPerSecond { get; set; } = 0.02f;
	[Property, Group("Flare Gun"), Range(0f, 1f)] public float FlareMaxChance { get; set; } = 0.9f;

	private sealed class Slot
	{
		public GameSupplyCrate Crate;
		public float ReadyAt;
	}

	private readonly List<Slot> _slots = new();
	private CrateSpawnCoverage _coverage;
	private Vector3 _coverageOrigin;
	private float _coverageRetryAt;
	private bool _spawnFailureLogged;
	private bool _roundStarted;
	private System.Guid _roundId;
	private int _initialDeliveriesRemaining;
	private float _nextDeliveryAt;

	protected override void OnStart()
	{
		if (!Networking.IsHost)
		{
			return;
		}

		Rifle ??= ResourceLibrary.Get<GameWeaponDefinition>("weapons/rifle.weapon");
		Shotgun ??= ResourceLibrary.Get<GameWeaponDefinition>("weapons/shotgun.weapon");
		if (MaxCrates < 1 || MaxCrates > 50 || !float.IsFinite(RespawnDelay) || RespawnDelay <= 0f
			|| InitialCrates < 1 || InitialCrates > 50 || !float.IsFinite(DeliveryInterval) || DeliveryInterval <= 0f
			|| !float.IsFinite(SpawnRadius) || SpawnRadius < 100f
			|| MinDrops < 1 || MaxDrops < MinDrops
			|| Rifle == null || Shotgun == null || !Rifle.Validate() || !Shotgun.Validate())
		{
			Log.Error("CrateSpawner requires valid spawning settings, 1 <= MinDrops <= MaxDrops, and rifle/shotgun resources.");
			Enabled = false;
			return;
		}
	}

	protected override void OnUpdate()
	{
		if (!Networking.IsHost)
		{
			return;
		}

		var manager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		if (manager.IsValid() && manager.State != GameState.InProgress)
		{
			ResetSpawning();
			return;
		}

		if (manager.IsValid() && !manager.TimelineReady)
		{
			return;
		}

		var roundId = manager.IsValid() ? manager.Round.RoundId : System.Guid.Empty;
		if (_roundStarted && _roundId != roundId)
		{
			ResetSpawning();
			return;
		}

		if (!PrepareCoverage())
		{
			return;
		}

		var targetCount = _coverage.GetCrateCount(referenceCount: MaxCrates, referenceRadius: SpawnRadius);
		if (!_roundStarted)
		{
			_roundStarted = true;
			_roundId = roundId;
			// A client taking over as host must count deliveries already in flight or landed.
			foreach (var crate in Scene.GetAllComponents<GameSupplyCrate>().Where(crate => crate.Kind == GameCrateKind.Supply))
			{
				_slots.Add(new Slot { Crate = crate });
			}

			_initialDeliveriesRemaining = _slots.Count == 0 ? System.Math.Min(InitialCrates, targetCount) : 0;
			_nextDeliveryAt = Time.Now + (_slots.Count == 0 ? 0f : DeliveryInterval);
		}

		while (_slots.Count < targetCount)
		{
			_slots.Add(new Slot());
		}

		foreach (var slot in _slots)
		{
			if (slot.Crate != null)
			{
				if (slot.Crate.IsValid())
				{
					continue;
				}

				slot.Crate = null;
				slot.ReadyAt = Time.Now + RespawnDelay;
			}
		}

		foreach (var slot in _slots)
		{
			if (Time.Now < _nextDeliveryAt)
			{
				break;
			}

			if (slot.Crate.IsValid() || Time.Now < slot.ReadyAt)
			{
				continue;
			}

			if (TryFindPosition(out var position))
			{
				slot.Crate = GameSupplyCrate.Spawn(
					groundPosition: position,
					rifle: Rifle,
					shotgun: Shotgun,
					minDrops: MinDrops,
					maxDrops: MaxDrops
				);
				if (slot.Crate.IsValid())
				{
					_spawnFailureLogged = false;
					if (_initialDeliveriesRemaining > 0)
					{
						_initialDeliveriesRemaining--;
					}

					_nextDeliveryAt = Time.Now + (_initialDeliveriesRemaining > 0 ? 0f : DeliveryInterval);
					continue;
				}
			}
			else if (!_spawnFailureLogged)
			{
				Log.Warning("CrateSpawner could not find clear connected ground; retrying in one second.");
				_spawnFailureLogged = true;
			}

			slot.ReadyAt = Time.Now + 1f;
			_nextDeliveryAt = Time.Now + 1f;
		}
	}

	private void ResetSpawning()
	{
		if (!_roundStarted)
		{
			return;
		}

		foreach (var slot in _slots)
		{
			if (slot.Crate.IsValid())
			{
				slot.Crate.GameObject.Destroy();
			}
		}

		_slots.Clear();
		_roundStarted = false;
		_roundId = System.Guid.Empty;
		_initialDeliveriesRemaining = 0;
		_nextDeliveryAt = 0f;
		_coverage = null;
		_coverageRetryAt = 0f;
		_spawnFailureLogged = false;
	}

	/// <summary>
	/// Host only. Zero unless someone is dead and fewer flares (pickups plus flares in the air) exist than dead players.
	/// Otherwise it rises the longer the longest-dead player has been dead so nobody is stuck waiting forever.
	/// </summary>
	public float GetFlareDropChance()
	{
		var players = Scene.GetAllComponents<GamePlayer>().ToList();
		var dead = players.Where(x => x.IsDead).ToList();
		if (dead.Count == 0)
		{
			return 0f;
		}

		var flaresInPlay = Scene.GetAllComponents<GameReviveFlare>().Count()
			+ Scene.GetAllComponents<GameLootPickup>().Count(x => x.Definition.Effect == LootEffect.ReviveFlare && !x.Claimed);
		if (flaresInPlay >= dead.Count)
		{
			return 0f;
		}

		var longestDeadSeconds = dead.Max(x => Time.Now - x.DeathTime);
		return (FlareBaseChance + FlareChanceGainPerSecond * longestDeadSeconds).Clamp(0f, FlareMaxChance);
	}

	internal bool TryFindPosition(out Vector3 position)
	{
		position = default;
		if (!PrepareCoverage())
		{
			return false;
		}

		for (var attempt = 0; attempt < 24; attempt++)
		{
			var cellIndex = Game.Random.Int(0, _coverage.RemainingCellCount - 1);
			var cell = _coverage.TakeCell(cellIndex);
			if (!TryFindNavigableGround(cell, out var candidate))
			{
				continue;
			}

			var hasNearbyCrate = Scene.GetAllComponents<GameSupplyCrate>()
				.Any(crate => (crate.WorldPosition - candidate).Length < 100f);
			if (hasNearbyCrate)
			{
				continue;
			}

			var hasNearbyAirdrop = Scene.GetAllComponents<GameWeaponAirdrop>()
				.Any(drop => (drop.DropPosition - candidate).Length < 100f);
			if (hasNearbyAirdrop)
			{
				continue;
			}

			var hasNearbyPlayer = Scene.GetAllComponents<GamePlayer>()
				.Any(player => (player.WorldPosition - candidate).Length < 100f);
			if (hasNearbyPlayer)
			{
				continue;
			}

			var bounds = ClearanceBounds;
			var clearance = Scene.Trace.Box(
				bbox: bounds,
				from: candidate,
				to: candidate
			).Run();
			if (clearance.Hit || clearance.StartedSolid)
			{
				continue;
			}

			position = candidate;
			return true;
		}

		position = default;
		return false;
	}

	private static BBox ClearanceBounds
	{
		get
		{
			var minimum = new Vector3(
				x: -21f,
				y: -21f,
				z: 1f
			);
			var maximum = new Vector3(
				x: 21f,
				y: 21f,
				z: 64f
			);
			return new BBox(minimum, maximum);
		}
	}

	private bool PrepareCoverage()
	{
		if (Time.Now < _coverageRetryAt)
		{
			return false;
		}

		if (!Scene.NavMesh.IsEnabled)
		{
			if (!_spawnFailureLogged)
			{
				Log.Warning("CrateSpawner requires an enabled navigation mesh; retrying in one second.");
				_spawnFailureLogged = true;
			}

			_coverageRetryAt = Time.Now + 1f;
			return false;
		}

		if (Scene.NavMesh.IsGenerating || Scene.NavMesh.IsDirty)
		{
			_coverage = null;
			return false;
		}

		if (_coverage == null)
		{
			var spawn = Scene.GetAllComponents<SpawnPoint>().FirstOrDefault();
			_coverageOrigin = spawn.IsValid() ? spawn.WorldPosition : WorldPosition;
			var bounds = Scene.NavMesh.Bounds;
			if (!float.IsFinite(bounds.Size.x) || !float.IsFinite(bounds.Size.y)
				|| bounds.Size.x <= 0f || bounds.Size.y <= 0f)
			{
				if (!_spawnFailureLogged)
				{
					Log.Warning("CrateSpawner requires valid navigation bounds; retrying in one second.");
					_spawnFailureLogged = true;
				}

				_coverageRetryAt = Time.Now + 1f;
				return false;
			}

			_coverage = new CrateSpawnCoverage(bounds);
		}

		_coverage.Advance(budget: 16, resolve: TryFindNavigableGround);
		if (!_coverage.IsComplete)
		{
			return false;
		}

		if (_coverage.Positions.Count == 0)
		{
			if (!_spawnFailureLogged)
			{
				Log.Warning("CrateSpawner found no reachable navigation ground; retrying in one second.");
				_spawnFailureLogged = true;
			}

			_coverage = null;
			_coverageRetryAt = Time.Now + 1f;
			return false;
		}

		return true;
	}

	private bool TryFindNavigableGround(BBox bounds, out Vector3 ground)
	{
		ground = default;
		var point = Scene.NavMesh.GetRandomPoint(bounds);
		if (!point.HasValue)
		{
			return false;
		}

		var pathRequest = new CalculatePathRequest
		{
			Start = _coverageOrigin,
			Target = point.Value
		};
		var path = Scene.NavMesh.CalculatePath(pathRequest);
		if (path.Status != NavMeshPathStatus.Complete
			|| !TryFindGround(
				candidate: point.Value,
				up: 8f,
				down: 32f,
				ground: out ground
			))
		{
			return false;
		}

		for (var x = -20f; x <= 20f; x += 40f)
		{
			for (var y = -20f; y <= 20f; y += 40f)
			{
				var offset = new Vector3(
					x: x,
					y: y,
					z: 0f
				);
				var corner = ground + offset;
				if (!TryFindGround(
					candidate: corner,
					up: 4f,
					down: 4f,
					ground: out _
				))
				{
					return false;
				}
			}
		}

		return true;
	}

	private bool TryFindGround(
		Vector3 candidate,
		float up,
		float down,
		out Vector3 ground
	)
	{
		var start = candidate + Vector3.Up * up;
		var end = candidate - Vector3.Up * down;
		var trace = Scene.Trace.FromTo(start, end).IgnoreDynamic().Run();
		ground = trace.EndPosition;
		return trace.Hit && !trace.StartedSolid && trace.Normal.z >= 0.9f
			&& (!trace.GameObject.IsValid() || !trace.GameObject.GetComponentInParent<GameEntity>().IsValid());
	}
}

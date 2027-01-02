using Sandbox;

/// <summary>Host-authoritative objectives and departure manifest, replicated with the round rather than the scene manager.</summary>
public sealed partial class GameExtraction : Component
{
	[Property, Sync(SyncFlags.FromHost)] public float RelayWorkSeconds { get; set; } = 8f;
	[Property, Sync(SyncFlags.FromHost)] public float PickupArrivalSeconds { get; set; } = 45f;
	[Property, Sync(SyncFlags.FromHost)] public float BoardingWindowSeconds { get; set; } = 25f;
	[Sync(SyncFlags.FromHost)] public float BoardingRadius { get; set; } = 180f;
	[Sync(SyncFlags.FromHost)] public ExtractionPhase Phase { get; private set; }
	[Sync(SyncFlags.FromHost)] public ExtractionPhase DeparturePhase { get; private set; }
	[Sync(SyncFlags.FromHost)] public ExtractionOutcome Outcome { get; private set; }
	[Sync(SyncFlags.FromHost)] public bool ObjectivesPlaced { get; private set; }
	[Sync(SyncFlags.FromHost)] public Vector3 RelayPosition { get; private set; }
	[Sync(SyncFlags.FromHost)] public Vector3 LandingPosition { get; private set; }
	[Sync(SyncFlags.FromHost)] public float RelayProgress { get; private set; }
	[Sync(SyncFlags.FromHost)] public float PhaseEndsAt { get; private set; }
	[Sync(SyncFlags.FromHost)] public float PickupCalledAt { get; private set; }
	[Sync(SyncFlags.FromHost)] public bool RescueEventStarted { get; private set; }
	[Sync(SyncFlags.FromHost)] public bool MinibossSpawned { get; private set; }
	[Sync(SyncFlags.FromHost)] public int RescuedFollowers { get; private set; }
	[Sync(SyncFlags.FromHost)] public int TotalSurvivors { get; private set; }
	[Sync(SyncFlags.FromHost)] public int ExtractedSurvivors { get; private set; }
	[Sync(SyncFlags.FromHost)] public int RequiredRescuedSurvivors { get; private set; }
	[Sync(SyncFlags.FromHost)] public Vector3 RoundStartPosition { get; private set; }
	[Property, Sync(SyncFlags.FromHost)] public float MinimumObjectiveTravel { get; set; } = 900f;
	[Property, Sync(SyncFlags.FromHost)] public float MinimumSiteSeparation { get; set; } = 600f;
	[Sync(SyncFlags.FromHost)] public NetList<ExtractionPlayerSeat> Players { get; private set; } = new();

	private const float InteractionRadius = 110f;
	private GameManager _manager;
	private readonly Dictionary<GamePlayer, float> _relayWorkers = new();
	private float _nextPlacementAttempt;
	private float _nextRescueAttempt;
	private float _nextMinibossAttempt;
	private bool _wasHost;
	public GameManager Manager
	{
		get
		{
			if (!_manager.IsValid())
			{
				_manager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
			}

			return _manager;
		}
	}

	public float SecondsRemaining => Manager.IsValid() ? System.MathF.Max(0f, PhaseEndsAt - Manager.ElapsedSeconds) : 0f;
	public int BoardedPlayers => Players.Count(player => player.Boarded);
	public int ExtractedPlayers => Players.Count(player => player.Extracted);
	public Vector3 TransportPosition
	{
		get
		{
			var height = Phase == ExtractionPhase.Inbound ? (SecondsRemaining / 6f).Clamp(0f, 1f) * 650f : 0f;
			if (Phase == ExtractionPhase.Departed && Manager.IsValid())
			{
				var clock = GetComponent<GameRoundState>().RoundClock.Relative;
				height = System.MathF.Max(0f, clock - Manager.ElapsedSeconds) * 180f;
			}

			return LandingPosition + Vector3.Up * height;
		}
	}
	public float SpawnIntervalMultiplier
	{
		get
		{
			var duration = PhaseEndsAt - PickupCalledAt;
			var progress = duration > 0f ? 1f - SecondsRemaining / duration : 1f;
			return ExtractionRules.SpawnIntervalMultiplier(Phase, progress);
		}
	}

	protected override void OnStart()
	{
		if (!Networking.IsHost)
		{
			return;
		}

		if (!float.IsFinite(MinimumObjectiveTravel) || MinimumObjectiveTravel < 300f
			|| !float.IsFinite(MinimumSiteSeparation) || MinimumSiteSeparation < 200f)
		{
			Log.Error("Extraction travel must be at least 300 units and site separation at least 200 units.");
			Enabled = false;
			return;
		}

		RelayWorkSeconds = ValidDuration(RelayWorkSeconds, 8f);
		PickupArrivalSeconds = ValidDuration(PickupArrivalSeconds, 45f);
		BoardingWindowSeconds = ValidDuration(BoardingWindowSeconds, 25f);
		BoardingRadius = float.IsFinite(BoardingRadius) ? BoardingRadius.Clamp(100f, 400f) : 180f;
	}

	private static float ValidDuration(float seconds, float fallback)
	{
		return float.IsFinite(seconds) ? seconds.Clamp(1f, 180f) : fallback;
	}

	protected override void OnUpdate()
	{
		UpdateVisuals();
		if (!Networking.IsHost || !Manager.IsValid() || Manager.State != GameState.InProgress)
		{
			_wasHost = false;
			return;
		}

		if (!_wasHost)
		{
			// A replacement host must receive fresh hold heartbeats, never finish the old host's held input.
			_relayWorkers.Clear();
			_wasHost = true;
		}

		TrackPlayers();
		if (RequiredRescuedSurvivors == 0)
		{
			var firstPlayer = Scene.GetAllComponents<GamePlayer>().FirstOrDefault(IsLiving);
			if (!firstPlayer.IsValid())
			{
				return;
			}

			var roundStartPlayers = System.Math.Max(1, Connection.All.Count);
			RequiredRescuedSurvivors = ExtractionRules.RequiredSurvivors(roundStartPlayers);
			RoundStartPosition = firstPlayer.WorldPosition;
		}
		if (!ObjectivesPlaced)
		{
			TryPlaceObjectives();
			return;
		}

		UpdateSurvivors();
		if (Phase <= ExtractionPhase.Ready)
		{
			var preparation = ExtractionRules.PreparationPhase(
				livingRescued: RescuedFollowers,
				required: RequiredRescuedSurvivors,
				relayProgress: RelayProgress
			);
			if (preparation != Phase)
			{
				var moment = preparation == ExtractionPhase.Rescue
					? "Rescue replacement survivors before calling pickup"
					: "Rescue requirement met";
				SetPhase(preparation, moment);
			}
		}

		if (Phase == ExtractionPhase.Relay)
		{
			var working = _relayWorkers.Any(pair => pair.Key.IsValid() && IsLiving(pair.Key)
				&& Manager.ElapsedSeconds <= pair.Value && NearRelay(pair.Key));
			RelayProgress = ExtractionRules.RelayProgress(
				current: RelayProgress,
				delta: Time.Delta,
				duration: System.MathF.Max(1f, RelayWorkSeconds),
				working: working
			);
			if (RelayProgress >= 1f)
			{
				SetPhase(ExtractionPhase.Ready, "Relay online — call pickup when ready");
			}
		}
		else if (Phase == ExtractionPhase.Inbound)
		{
			SpawnMiniboss();
			if (SecondsRemaining <= 0f)
			{
				PhaseEndsAt = Manager.ElapsedSeconds + System.MathF.Max(5f, BoardingWindowSeconds);
				SetPhase(ExtractionPhase.Boarding, "Pickup landed — boarding window open");
			}
		}
		else if (Phase == ExtractionPhase.Boarding)
		{
			UpdateBoarding();
			if (SecondsRemaining <= 0f)
			{
				Depart();
			}
		}
	}

	private void TrackPlayers()
	{
		foreach (var player in Scene.GetAllComponents<GamePlayer>())
		{
			var id = PlayerId(player);
			if (id == 0 || Players.Any(existing => existing.SteamId == id))
			{
				continue;
			}

			var seat = new ExtractionPlayerSeat(SteamId: id, Name: player.Stats.PlayerName);
			Players.Add(seat);
		}
	}

	public bool IsBoarded(GamePlayer player)
	{
		var id = PlayerId(player);
		return id != 0 && Players.Any(seat => seat.SteamId == id && seat.Boarded);
	}

	private static ulong PlayerId(GamePlayer player)
	{
		return player.IsValid() && player.Stats.IsValid() ? player.Stats.OwnerSteamId : 0;
	}

	private bool IsLiving(GamePlayer player)
	{
		return player.IsValid() && player.Active && !player.IsDead && !player.IsRoundOver;
	}

	private bool NearRelay(GamePlayer player)
	{
		return Inside(
			position: player.WorldPosition,
			center: RelayPosition,
			radius: InteractionRadius
		) && HasRelaySight(player);
	}

	private bool HasRelaySight(GamePlayer player)
	{
		var trace = Scene.Trace.FromTo(
			from: player.WorldPosition + Vector3.Up * 40f,
			to: RelayPosition + Vector3.Up * 40f
		).IgnoreGameObjectHierarchy(player.GameObject).WithoutTags(RelayCollisionTag).IgnoreDynamic().Run();
		return !trace.Hit && !trace.StartedSolid;
	}

	public bool InBoardingZone(Vector3 position)
	{
		return Inside(
			position: position,
			center: LandingPosition,
			radius: BoardingRadius
		);
	}

	private static bool Inside(
		Vector3 position,
		Vector3 center,
		float radius
	)
	{
		var difference = position - center;
		return ExtractionRules.InZone(
			horizontalDistance: difference.WithZ(0f).Length,
			heightDifference: difference.z,
			radius: radius
		);
	}

	public bool CanInteract(GamePlayer player)
	{
		if (!ObjectivesPlaced || !IsLiving(player) || !Manager.IsValid() || Manager.State != GameState.InProgress)
		{
			return false;
		}

		return (Phase is ExtractionPhase.Relay or ExtractionPhase.Ready && NearRelay(player))
			|| (Phase == ExtractionPhase.Boarding && SecondsRemaining > 0f
				&& (IsBoarded(player) || InBoardingZone(player.WorldPosition)));
	}

	/// <summary>Called only by the player's owner-authorized RPC; all state and range are rechecked here.</summary>
	public void Interact(GamePlayer player, bool pressed)
	{
		if (!Networking.IsHost || !CanInteract(player))
		{
			return;
		}

		if (Phase == ExtractionPhase.Relay)
		{
			_relayWorkers[player] = Manager.ElapsedSeconds + 0.35f;
		}
		else if (pressed && Phase == ExtractionPhase.Ready)
		{
			UpdateSurvivors();
			if (RescuedFollowers < RequiredRescuedSurvivors)
			{
				SetPhase(ExtractionPhase.Rescue, "Rescue replacement survivors before calling pickup");
				return;
			}

			PickupCalledAt = Manager.ElapsedSeconds;
			PhaseEndsAt = PickupCalledAt + System.MathF.Max(5f, PickupArrivalSeconds);
			SetPhase(ExtractionPhase.Inbound, "Pickup called — incoming swarm");
			SpawnMiniboss();
		}
		else if (pressed && Phase == ExtractionPhase.Boarding)
		{
			var id = PlayerId(player);
			for (var i = 0; i < Players.Count; i++)
			{
				var seat = Players[i];
				if (seat.SteamId == id)
				{
					var exit = player.WorldPosition;
					if (seat.Boarded && !TryFindBoardingExit(player: player, position: out exit))
					{
						Log.Warning("Pickup exit is obstructed; remain aboard until the door is clear.");
						return;
					}

					Players[i] = seat with { Boarded = !seat.Boarded };
					if (seat.Boarded)
					{
						player.WorldPosition = exit;
					}
					else
					{
						player.WorldPosition = PlayerCabinPosition(player);
					}
					return;
				}
			}
		}
	}

	private void UpdateBoarding(bool departureLock = false)
	{
		var living = Scene.GetAllComponents<GamePlayer>().Where(IsLiving).ToList();
		for (var i = 0; i < Players.Count; i++)
		{
			var seat = Players[i];
			var player = living.FirstOrDefault(candidate => PlayerId(candidate) == seat.SteamId);
			if (!player.IsValid() && !departureLock
				&& Manager.Round.DepartedPlayers.TryGetValue(seat.SteamId, out var rejoining)
				&& rejoining.Health > 0f && rejoining.SinceLeft < GameManager.RejoinGraceSeconds)
			{
				continue;
			}

			if (seat.Boarded && !player.IsValid())
			{
				Players[i] = seat with { Boarded = false };
			}
			else if (seat.Boarded)
			{
				player.WorldPosition = PlayerCabinPosition(player);
			}
		}
	}

	public Vector3 PlayerCabinPosition(GamePlayer player)
	{
		var index = System.Math.Max(0, Players.ToList().FindIndex(seat => seat.SteamId == PlayerId(player)));
		return TransportPosition + new Vector3(
			x: (index % 4 - 1.5f) * 26f,
			y: index % 2 == 0 ? 25f : -25f,
			z: 58f
		);
	}

	internal Vector3 SurvivorCabinPosition(GameSurvivor survivor)
	{
		var index = System.Math.Max(0, Survivors.ToList().FindIndex(seat => seat.Id == survivor.GameObject.Id));
		return TransportPosition + new Vector3(
			x: (index % 4 - 1.5f) * 22f,
			y: index % 2 == 0 ? 48f : -48f,
			z: 58f
		);
	}

	private bool TryFindBoardingExit(GamePlayer player, out Vector3 position)
	{
		foreach (var side in new[] { 1f, -1f })
		{
			var candidate = LandingPosition + Vector3.Left * (side * 135f);
			var ground = Scene.Trace.FromTo(
				from: candidate + Vector3.Up * 80f,
				to: candidate - Vector3.Up * 80f
			).IgnoreGameObjectHierarchy(player.GameObject).IgnoreDynamic().Run();
			if (!ground.Hit || ground.StartedSolid)
			{
				continue;
			}

			candidate = ground.EndPosition + Vector3.Up * 2f;
			var clearance = Scene.Trace.Box(
				bbox: new BBox(
					mins: new Vector3(
						x: -16f,
						y: -16f,
						z: 2f
					),
					maxs: new Vector3(
						x: 16f,
						y: 16f,
						z: 72f
					)
				),
				from: candidate,
				to: candidate
			).IgnoreGameObjectHierarchy(player.GameObject).Run();
			if (!clearance.Hit && !clearance.StartedSolid)
			{
				position = candidate;
				return true;
			}
		}

		position = default;
		return false;
	}

	private void SetPhase(ExtractionPhase phase, string moment)
	{
		if (phase == ExtractionPhase.Departed)
		{
			DeparturePhase = Phase;
		}

		Phase = phase;
		Manager.RecordRoundMoment(moment);
	}

	private void Depart()
	{
		UpdateBoarding(departureLock: true);
		ExtractBoardedSurvivors();
		for (var i = 0; i < Players.Count; i++)
		{
			var seat = Players[i];
			Players[i] = seat with { Extracted = seat.Boarded };
			var label = seat.Boarded ? "extracted" : "left behind";
			Manager.RecordRoundMoment($"{seat.Name} {label}");
		}

		Outcome = ExtractionRules.Result(
			extractedPlayers: ExtractedPlayers,
			totalPlayers: Players.Count,
			extractedSurvivors: ExtractedSurvivors,
			totalSurvivors: TotalSurvivors
		);
		SetPhase(ExtractionPhase.Departed, $"Pickup departed — {Outcome}");
		Manager.FinishExtraction(Outcome);
	}

	public void Fail()
	{
		if (!Networking.IsHost || !Manager.IsValid() || Manager.State != GameState.InProgress
			|| Phase == ExtractionPhase.Departed)
		{
			return;
		}

		for (var i = 0; i < Players.Count; i++)
		{
			Players[i] = Players[i] with { Boarded = false, Extracted = false };
		}

		BoardedFollowers = 0;
		Outcome = ExtractionOutcome.Failed;
		SetPhase(ExtractionPhase.Departed, "Extraction failed — team overrun");
		Manager.FinishExtraction(Outcome);
	}

	private void SpawnMiniboss()
	{
		if (MinibossSpawned || Manager.ElapsedSeconds < _nextMinibossAttempt)
		{
			return;
		}

		_nextMinibossAttempt = Manager.ElapsedSeconds + 2f;
		if (Scene.GetAllComponents<GameEnemy>().Any(existing => existing.Active && existing.IsMiniboss && existing.Health > 0f))
		{
			MinibossSpawned = true;
			return;
		}

		var spawner = Scene.GetAllComponents<GameEnemySpawner>().FirstOrDefault(candidate => candidate.Active);
		if (!spawner.IsValid())
		{
			return;
		}

		var enemy = spawner.SpawnMiniboss();
		if (enemy.IsValid())
		{
			MinibossSpawned = true;
			Manager.RecordRoundMoment("Extraction miniboss arrived");
		}
	}
}

using Sandbox;

public enum GameState
{
	InProgress,
	Ended
}

public sealed class GameManager : Component, IGameEventWorld
{
	public const string BossDefeatedMoment = "Boss defeated";

	[Group("Game Settings"), Description("Ends the game as soon as every player is dead, since nobody is left to fire a revive flare. Turn off while debugging revives.")][Property] public bool ShouldEndWhenAllDead { get; set; } = true;
	public GameState State => Round.IsValid() ? Round.State : GameState.InProgress;
	public GameMode Mode => Round.IsValid() ? Round.Mode : GameModeSelection.Selected;
	public GameExtraction Extraction => Round.IsValid() ? Round.GetComponent<GameExtraction>() : null;
	[Group("Extraction"), Property, Range(1f, 60f)] public float RelayWorkSeconds { get; set; } = 8f;
	[Group("Extraction"), Property, Range(5f, 180f)] public float PickupArrivalSeconds { get; set; } = 45f;
	[Group("Extraction"), Property, Range(5f, 120f)] public float BoardingWindowSeconds { get; set; } = 25f;
	[Group("Extraction"), Property, Range(100f, 400f)] public float BoardingRadius { get; set; } = 180f;
	[Group("Extraction"), Property, Range(300f, 3000f)] public float MinimumObjectiveTravel { get; set; } = 900f;
	[Group("Extraction"), Property, Range(200f, 1500f)] public float MinimumSiteSeparation { get; set; } = 600f;

	[Group("Scene Transition")][Property] public string LobbyScene { get; set; }
	[Group("Scene Transition")][Property] public string GameScene { get; set; } = "scenes/game.scene";

	/// <summary>False on a client until the host's round state has arrived.</summary>
	public bool TimelineReady => Round.IsValid();
	public IReadOnlyList<GameStatMoment> RoundMoments => Round.IsValid() ? Round.RoundMoments : [];
	public IReadOnlyList<GameScheduledEvent> ScheduledEvents => Round.IsValid() ? Round.ScheduledEvents : [];
	internal const float RejoinGraceSeconds = 15f;
	private GameRoundState _round;
	private bool _isChangingScene;
	private GameEventSchedule _eventSchedule;
	private GameEventSchedule _weatherSchedule;
	private IReadOnlyDictionary<GameEventKind, IGameEventAction> _eventActions;
	private readonly Dictionary<int, float> _nextEventAttempts = new();
	private bool _weatherBusyLogged;

	public GameRoundState Round
	{
		get
		{
			if (!_round.IsValid())
			{
				_round = GetComponentInChildren<GameRoundState>();
			}

			return _round;
		}
	}

	public float ElapsedSeconds
	{
		get
		{
			if (!Round.IsValid())
			{
				return 0f;
			}

			return Round.State == GameState.Ended ? Round.RoundEndedAt : System.Math.Max(0f, Round.RoundClock.Relative);
		}
	}

	public IEnumerable<GameTimelineEvent> TimelineEvents
	{
		get
		{
			var events = new List<GameTimelineEvent>();
			if (TimelineReady)
			{
				foreach (var scheduled in ScheduledEvents)
				{
					var definition = GameEventCatalog.Get(scheduled.Kind);
					var timelineEvent = new GameTimelineEvent(
						Seconds: scheduled.Seconds,
						Icon: definition.Icon,
						Label: definition.Label
					);
					events.Add(timelineEvent);
				}
			}
			var extraction = Extraction;
			if (extraction.IsValid() && extraction.Phase is ExtractionPhase.Inbound or ExtractionPhase.Boarding)
			{
				var inbound = extraction.Phase == ExtractionPhase.Inbound;
				var pickupEvent = new GameTimelineEvent(
					Seconds: extraction.PhaseEndsAt,
					Icon: inbound ? "flight_land" : "flight_takeoff",
					Label: inbound ? "Rescue pickup arrives" : "Rescue pickup departs"
				);
				events.Add(pickupEvent);
			}
			return events.OrderBy(timelineEvent => timelineEvent.Seconds);
		}
	}

	protected override void OnStart()
	{
		if (Networking.IsHost)
		{
			PrepareHost();
		}
	}

	/// <summary>Set up host-only state, continuing the current round when a previous host left it running.</summary>
	private void PrepareHost()
	{
		_eventSchedule = GameModeRules.CreateSchedule(Mode);
		_weatherSchedule = new GameEventSchedule(category: GameEventCategory.Weather);
		_eventActions = GameEventActions.Create(GameObject);
		if (Round.IsValid())
		{
			_eventSchedule.Resume(slotRollSeconds: Round.SlotRollSeconds);
			ResumeWeatherSchedule();
		}
		else
		{
			StartRound();
		}
	}

	private void StartRound()
	{
		// The scene-authored manager is snapshot-only; sync properties need a network object.
		var roundObject = new GameObject(
			parent: GameObject,
			enabled: true,
			name: "Round State"
		);
		roundObject.NetworkMode = NetworkMode.Object;
		_round = roundObject.AddComponent<GameRoundState>();
		_round.Mode = GameModeSelection.Selected;
		_round.RoundId = System.Guid.NewGuid();
		_round.RoundClock = 0f;
		if (_round.Mode == GameMode.Extraction)
		{
			var extraction = roundObject.AddComponent<GameExtraction>();
			extraction.RelayWorkSeconds = RelayWorkSeconds;
			extraction.PickupArrivalSeconds = PickupArrivalSeconds;
			extraction.BoardingWindowSeconds = BoardingWindowSeconds;
			extraction.BoardingRadius = BoardingRadius;
			extraction.MinimumObjectiveTravel = MinimumObjectiveTravel;
			extraction.MinimumSiteSeparation = MinimumSiteSeparation;
		}
		RecordRoundMoment("Round started");
		ScheduleEvents();

		var spawnOptions = new NetworkSpawnOptions
		{
			AlwaysTransmit = true,
			OrphanedMode = NetworkOrphaned.Host
		};
		if (!roundObject.NetworkSpawn(spawnOptions))
		{
			// The host can still play the round, so keep its local state.
			Log.Error("Failed to network-spawn the round state; clients will not see the event timeline.");
		}
	}

	protected override void OnUpdate()
	{
		if (!Networking.IsHost || State == GameState.Ended)
		{
			return;
		}

		// Clients skip host setup in OnStart, so do it here if one takes over the round.
		if (_eventSchedule == null)
		{
			PrepareHost();
		}
		else if (_weatherSchedule == null)
		{
			// A running pre-separation round retains its gameplay schedule on hotload.
			_weatherSchedule = new GameEventSchedule(category: GameEventCategory.Weather);
			ResumeWeatherSchedule();
		}

		if (ShouldEndWhenAllDead && AreAllPlayersDead())
		{
			if (Mode == GameMode.Extraction && Extraction.IsValid())
			{
				Extraction.Fail();
				return;
			}
			GameSounds.Broadcast(path: GameSounds.RoundLost, position: WorldPosition);
			EndGame();
			return;
		}

		UpdateEvents();
	}

	private void ScheduleEvents()
	{
		if (Mode != GameMode.Extraction)
		{
			ScheduleEvents(schedule: _eventSchedule, rollSeconds: Round.SlotRollSeconds);
		}

		ScheduleEvents(schedule: _weatherSchedule, rollSeconds: Round.WeatherSlotRollSeconds);
	}

	private void ResumeWeatherSchedule()
	{
		// Old rounds have no weather slot snapshot. Begin now, without replaying missed weather.
		var rolls = Round.WeatherSlotRollSeconds.Count == 0
			? new[] { ElapsedSeconds }
			: Round.WeatherSlotRollSeconds.ToArray();
		_weatherSchedule.Resume(slotRollSeconds: rolls);
	}

	private void ScheduleEvents(GameEventSchedule schedule, NetList<float> rollSeconds)
	{
		var previousRoll = schedule.NextRollSeconds;
		var newlyScheduled = schedule.Advance(elapsedSeconds: ElapsedSeconds, random: () => Game.Random.Float());
		foreach (var scheduled in newlyScheduled)
		{
			Round.ScheduledEvents.Add(scheduled);
		}

		if (schedule.NextRollSeconds != previousRoll || rollSeconds.Count == 0)
		{
			rollSeconds.Clear();
			foreach (var seconds in schedule.SlotRollSeconds)
			{
				rollSeconds.Add(seconds);
			}
		}
	}

	private void UpdateEvents()
	{
		ScheduleEvents();
		for (var i = 0; i < ScheduledEvents.Count; i++)
		{
			var scheduled = ScheduledEvents[i];
			if (scheduled.Occurred || ElapsedSeconds < scheduled.Seconds)
			{
				continue;
			}

			var definition = GameEventCatalog.Get(scheduled.Kind);
			var schedule = definition.IsWeather ? _weatherSchedule : _eventSchedule;
			// Reservations only gate starts in their own category.
			if (!scheduled.IsFixed && schedule.IsReserved(ElapsedSeconds))
			{
				continue;
			}

			if (_nextEventAttempts.TryGetValue(i, out var nextAttempt) && ElapsedSeconds < nextAttempt)
			{
				continue;
			}

			if (!definition.TryStart(this))
			{
				_nextEventAttempts[i] = ElapsedSeconds + 1f;
				continue;
			}

			Round.ScheduledEvents[i] = scheduled with
			{
				Seconds = ElapsedSeconds,
				Occurred = true
			};
			_nextEventAttempts.Remove(i);
			RecordRoundMoment(definition.ArrivalLabel);
		}
	}

	public bool TryStartEvent(GameEventKind kind)
	{
		if (!Networking.IsHost || State != GameState.InProgress)
		{
			Log.Error("World events require the host and an active round.");
			return false;
		}

		if (Mode == GameMode.Extraction && kind == GameEventKind.Boss)
		{
			return false;
		}

		if (!_eventActions.TryGetValue(kind, out var action))
		{
			Log.Error($"No runtime action is registered for world event '{kind}'.");
			return false;
		}

		var definition = GameEventCatalog.Get(kind);
		if (definition.IsWeather)
		{
			if (action is not IGameWeatherAction)
			{
				Log.Error($"Weather event '{kind}' must expose its active state through IGameWeatherAction.");
				return false;
			}
			if (_eventActions.Values.OfType<IGameWeatherAction>().Any(weather => weather.IsWeatherActive))
			{
				if (!_weatherBusyLogged)
				{
					Log.Warning("Weather is already active; pending weather will retry without blocking gameplay events.");
					_weatherBusyLogged = true;
				}
				return false;
			}
		}

		var started = action.TryStart();
		if (started && definition.IsWeather)
		{
			_weatherBusyLogged = false;
		}
		return started;
	}

	public void BossDefeated(GameEnemy enemy)
	{
		if (!Networking.IsHost)
		{
			Log.Error("Only the host can end the match after a boss defeat.");
			return;
		}

		if (State != GameState.InProgress)
		{
			return;
		}

		if (Mode == GameMode.Extraction)
		{
			return;
		}

		if (!Round.BossSpawned || !enemy.IsValid() || enemy != Round.Boss || enemy.Health > 0f)
		{
			Log.Warning("Rejected a boss defeat for an enemy that is not the defeated match boss.");
			return;
		}

		RecordRoundMoment(BossDefeatedMoment);
		var participants = Scene.GetAllComponents<GamePlayer>()
			.Where(player => player.Active && player.GameObject.Network.Owner is { IsActive: true })
			.Select(player => (ulong)player.GameObject.Network.Owner.SteamId)
			.Distinct();
		Round.CompletionPlayers.AddRange(participants);
		Round.GlobalBossKillReporterSteamId = (ulong)Game.SteamId;
		Round.BossDefeated = true;
		GameSounds.Broadcast(path: GameSounds.RoundWon, position: WorldPosition);
		EndGame();
	}

	private bool AreAllPlayersDead()
	{
		List<GamePlayer> players = Scene.GetAllComponents<GamePlayer>().ToList();
		return players.Count > 0 && players.All(x => x.IsDead) && !IsLivingPlayerRejoining();
	}

	/// <summary>The other clients are briefly missing after the host changes, so do not end the round without them.</summary>
	private bool IsLivingPlayerRejoining()
	{
		return Round.DepartedPlayers.Values.Any(record => record.Health > 0f && record.SinceLeft < RejoinGraceSeconds);
	}

	public void FinishExtraction(ExtractionOutcome outcome)
	{
		if (!Networking.IsHost || State != GameState.InProgress || Mode != GameMode.Extraction
			|| outcome == ExtractionOutcome.None || !Extraction.IsValid() || Extraction.Outcome != outcome)
		{
			return;
		}

		var sound = outcome == ExtractionOutcome.Failed ? GameSounds.RoundLost : GameSounds.RoundWon;
		GameSounds.Broadcast(path: sound, position: WorldPosition);
		EndGame();
	}

	private void EndGame()
	{
		Round.RoundEndedAt = ElapsedSeconds;
		Round.State = GameState.Ended;
		RecordRoundMoment("Round ended");
		GamePlayerStats.EndRound(Scene);
	}

	/// <summary>Record actual event occurrences, not scheduled future events.</summary>
	public void RecordRoundMoment(string label, string icon = "")
	{
		if (!Networking.IsHost || !TimelineReady || string.IsNullOrWhiteSpace(label))
		{
			Log.Error("Round moments require the host, an initialized clock, and a label.");
			return;
		}

		Round.RoundMoments.Add(new GameStatMoment(
			Seconds: ElapsedSeconds,
			Kind: "world",
			Label: label,
			Icon: icon
		));
	}

	public void ReturnToLobby()
	{
		ChangeToScene(LobbyScene, "lobby");
	}

	public void StartNewGame()
	{
		GameModeSelection.Select(Mode);
		ChangeToScene(GameScene, "game");
	}

	private void ChangeToScene(string scenePath, string sceneLabel)
	{
		if (!Networking.IsHost)
		{
			Log.Error("Only the host can change scenes.");
			return;
		}

		if (_isChangingScene)
		{
			return;
		}

		if (string.IsNullOrWhiteSpace(scenePath))
		{
			Log.Error($"Cannot change scene because the {sceneLabel} scene is not set.");
			return;
		}

		var options = new SceneLoadOptions();
		if (!options.SetScene(scenePath))
		{
			Log.Error($"Could not set {sceneLabel} scene: {scenePath}");
			return;
		}

		_isChangingScene = true;
		if (!Game.ChangeScene(options))
		{
			_isChangingScene = false;
			Log.Error($"Could not change to {sceneLabel} scene: {scenePath}");
		}
	}
}

using Sandbox;

public enum GameState
{
	InProgress,
	Ended
}

public sealed class GameManager : Component, IGameEventWorld
{
	[Group("Game Settings"), Description("Ends the game as soon as every player is dead, since nobody is left to fire a revive flare. Turn off while debugging revives.")] [Property] public bool ShouldEndWhenAllDead { get; set; } = true;
	[Sync(SyncFlags.FromHost)] public GameState State { get; set; } = GameState.InProgress;

	[Group("Scene Transition")] [Property] public string LobbyScene { get; set; }
	[Group("Scene Transition")] [Property] public string GameScene { get; set; } = "scenes/game.scene";

	[Sync(SyncFlags.FromHost)] public float RoundElapsedSeconds { get; private set; }
	[Sync(SyncFlags.FromHost)] public bool TimelineReady { get; private set; }
	[Sync(SyncFlags.FromHost)] public NetList<GameStatMoment> RoundMoments { get; private set; } = new();
	[Sync(SyncFlags.FromHost)] public NetList<GameScheduledEvent> ScheduledEvents { get; private set; } = new();
	[Sync(SyncFlags.FromHost)] private float RoundEndedAt { get; set; }
	private bool _isChangingScene;
	private GameEventSchedule _eventSchedule;
	private IReadOnlyDictionary<GameEventKind, IGameEventAction> _eventActions;
	private readonly Dictionary<int, float> _nextEventAttempts = new();

	public float ElapsedSeconds => State == GameState.Ended ? RoundEndedAt : System.Math.Max(0f, RoundElapsedSeconds);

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
			return events.OrderBy(timelineEvent => timelineEvent.Seconds);
		}
	}

	protected override void OnStart()
	{
		if (Networking.IsHost)
		{
			_eventSchedule = new GameEventSchedule();
			_eventActions = GameEventActions.Create(GameObject);
			RoundElapsedSeconds = 0f;
			TimelineReady = true;
			RecordRoundMoment("Round started");
			ScheduleEvents();
		}
	}

	protected override void OnUpdate()
	{
		if (!Networking.IsHost || State == GameState.Ended)
		{
			return;
		}

		RoundElapsedSeconds += Time.Delta;

		if (ShouldEndWhenAllDead && AreAllPlayersDead())
		{
			EndGame();
			return;
		}

		UpdateEvents();
	}

	private void ScheduleEvents()
	{
		var newlyScheduled = _eventSchedule.Advance(elapsedSeconds: ElapsedSeconds, random: () => Game.Random.Float());
		foreach (var scheduled in newlyScheduled)
		{
			ScheduledEvents.Add(scheduled);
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

			// Failed random starts must not retry into a fixed event's reserved window.
			if (!scheduled.IsFixed && _eventSchedule.IsReserved(ElapsedSeconds))
			{
				continue;
			}

			if (_nextEventAttempts.TryGetValue(i, out var nextAttempt) && ElapsedSeconds < nextAttempt)
			{
				continue;
			}

			var definition = GameEventCatalog.Get(scheduled.Kind);
			if (!definition.TryStart(this))
			{
				_nextEventAttempts[i] = ElapsedSeconds + 1f;
				continue;
			}

			ScheduledEvents[i] = scheduled with
			{
				Seconds = ElapsedSeconds,
				Occurred = true
			};
			_nextEventAttempts.Remove(i);
			RecordRoundMoment(definition.ArrivalMoment ?? $"{definition.Label} arrived");
		}
	}

	public bool TryStartEvent(GameEventKind kind)
	{
		if (!Networking.IsHost || State != GameState.InProgress)
		{
			Log.Error("World events require the host and an active round.");
			return false;
		}

		if (!_eventActions.TryGetValue(kind, out var action))
		{
			Log.Error($"No runtime action is registered for world event '{kind}'.");
			return false;
		}

		return action.TryStart();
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

		var bossEvent = GetComponent<GameBossEvent>();
		if (!bossEvent.IsValid() || !bossEvent.Spawned || !enemy.IsValid() || enemy != bossEvent.Boss || enemy.Health > 0f)
		{
			Log.Warning("Rejected a boss defeat for an enemy that is not the defeated match boss.");
			return;
		}

		RecordRoundMoment("Boss defeated");
		EndGame();
	}

	private bool AreAllPlayersDead()
	{
		List<GamePlayer> players = Scene.GetAllComponents<GamePlayer>().ToList();
		return players.Count > 0 && players.All(x => x.IsDead);
	}

	private void EndGame()
	{
		RoundEndedAt = ElapsedSeconds;
		State = GameState.Ended;
		RecordRoundMoment("Round ended");
		GamePlayerStats.EndRound(Scene);
	}

	/// <summary>Record actual event occurrences, not scheduled future events.</summary>
	public void RecordRoundMoment(string label)
	{
		if (!Networking.IsHost || !TimelineReady || string.IsNullOrWhiteSpace(label))
		{
			Log.Error("Round moments require the host, an initialized clock, and a label.");
			return;
		}

		RoundMoments.Add(new GameStatMoment(
			Seconds: ElapsedSeconds,
			Kind: "world",
			Label: label
		));
	}

	public void ReturnToLobby()
	{
		ChangeToScene(LobbyScene, "lobby");
	}

	public void StartNewGame()
	{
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

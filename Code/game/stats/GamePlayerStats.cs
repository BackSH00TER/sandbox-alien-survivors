using Sandbox;

/// <summary>Per-player round stats. The host records values and every client reads them.</summary>
public sealed class GamePlayerStats : Component
{
	[Sync(SyncFlags.FromHost)] private NetDictionary<string, float> Values { get; set; } = new();
	[Sync(SyncFlags.FromHost)] public bool IsRoundOver { get; private set; }

	[Sync(SyncFlags.FromHost)] public NetList<GameStatBucket> HistoryBuckets { get; private set; } = new();
	[Sync(SyncFlags.FromHost)] public NetList<GameStatMoment> HistoryMoments { get; private set; } = new();
	[Sync(SyncFlags.FromHost)] public NetList<GameStatPoint> HistoryLevels { get; private set; } = new();
	[Sync(SyncFlags.FromHost)] public float HistoryDuration { get; private set; }

	private const float PublishSeconds = 1f;
	private readonly GameStatHistory _history = new();
	private bool _isHistoryLoaded;
	private TimeSince _sincePublish;
	private GameManager _manager;
	private TimeSince _sinceSubmit;

	/// <summary>Remembered because the owner's connection is already gone when their player is destroyed.</summary>
	public ulong OwnerSteamId { get; private set; }

	private GameManager Manager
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

	public string PlayerName => GameObject.Network.Owner?.DisplayName ?? GameObject.Name;

	public float Get(string key) => Values.TryGetValue(key, out float value) ? value : 0f;

	/// <summary>Copies the results for the end of round scoreboard.</summary>
	public ScoreboardPlayer ToScoreboardPlayer()
	{
		return new ScoreboardPlayer
		{
			SteamId = OwnerSteamId,
			Name = PlayerName,
			IsLocal = !IsProxy,
			Totals = Values.ToDictionary(pair => pair.Key, pair => pair.Value),
			Buckets = HistoryBuckets.ToList(),
			Moments = HistoryMoments.ToList(),
			Levels = HistoryLevels.ToList()
		};
	}

	/// <summary>Changes whenever any stat changes, so UI can tell when to redraw.</summary>
	public int ContentHash()
	{
		int hash = 0;
		foreach (KeyValuePair<string, float> pair in Values)
		{
			hash += System.HashCode.Combine(pair.Key, pair.Value);
		}

		return hash;
	}

	protected override void OnUpdate()
	{
		var owner = GameObject.Network.Owner;
		if (owner != null)
		{
			OwnerSteamId = owner.SteamId;
		}

		if (_sinceSubmit >= PublishSeconds && Manager.IsValid() && Manager.TimelineReady)
		{
			_sinceSubmit = 0f;
			GameLifetimeStats.Submit(this, Manager.Round);
		}

		if (!Networking.IsHost || IsRoundOver || _sincePublish < PublishSeconds)
		{
			return;
		}

		if (!Manager.IsValid() || !Manager.TimelineReady)
		{
			return;
		}

		_sincePublish = 0f;
		PublishHistory();
	}

	/// <summary>Every peer keeps the record, since a client only learns it is the next host around when this runs.</summary>
	protected override void OnDestroy()
	{
		if (Manager.IsValid() && Manager.TimelineReady)
		{
			GameLifetimeStats.Submit(this, Manager.Round);
		}

		if (OwnerSteamId == 0 || !Manager.IsValid() || !Manager.TimelineReady)
		{
			return;
		}

		Manager.Round.DepartedStats[OwnerSteamId] = new GameStatRecord
		{
			Totals = Values.ToDictionary(pair => pair.Key, pair => pair.Value),
			Buckets = HistoryBuckets.ToList(),
			Moments = HistoryMoments.ToList(),
			Levels = HistoryLevels.ToList(),
			Duration = HistoryDuration,
			IsRoundOver = IsRoundOver
		};
	}

	/// <summary>
	/// Host only. Syncs the buckets so a new host can continue the graph. Batched because hits are too frequent
	/// to send individually.
	/// </summary>
	private void PublishHistory()
	{
		if (!TryGetRoundSeconds(out var seconds))
		{
			return;
		}

		LoadHistory(seconds);
		var buckets = _history.Snapshot();
		for (var i = 0; i < buckets.Count; i++)
		{
			if (i >= HistoryBuckets.Count)
			{
				HistoryBuckets.Add(buckets[i]);
			}
			else if (HistoryBuckets[i] != buckets[i])
			{
				HistoryBuckets[i] = buckets[i];
			}
		}
	}

	/// <summary>
	/// Continue a rejoining player's stats and what a previous host published. Does nothing for a player's first
	/// host.
	/// </summary>
	private void LoadHistory(float seconds)
	{
		if (_isHistoryLoaded)
		{
			return;
		}

		_isHistoryLoaded = true;
		RestoreDepartedStats();
		_history.Restore(
			buckets: HistoryBuckets,
			totals: Values,
			seconds: seconds
		);
	}

	private void RestoreDepartedStats()
	{
		var owner = GameObject.Network.Owner;
		if (owner == null || !Manager.Round.DepartedStats.Remove(owner.SteamId, out var record))
		{
			return;
		}

		foreach (var total in record.Totals)
		{
			Values[total.Key] = total.Value;
		}

		HistoryBuckets.AddRange(record.Buckets);
		HistoryMoments.AddRange(record.Moments);
		HistoryLevels.AddRange(record.Levels);
		HistoryDuration = record.Duration;
		IsRoundOver = record.IsRoundOver;
	}

	public void Add(string key, float amount)
	{
		if (!float.IsFinite(amount) || amount <= 0f)
		{
			Log.Error("Stat amounts must be finite and positive.");
			return;
		}

		if (!TryGetRoundSeconds(out var seconds))
		{
			return;
		}

		LoadHistory(seconds);
		_history.Add(
			key: key,
			amount: amount,
			seconds: seconds
		);
		if (key == GameStatKeys.Deaths || key == GameStatKeys.TimesRevived || key.StartsWith("modifier."))
		{
			var row = GameStatCatalog.Sections.SelectMany(section => section.Rows).First(stat => stat.Key == key);
			var kind = key.StartsWith("modifier.") ? "modifier" : "survival";
			var icon = key == GameStatKeys.Deaths ? "/ui/icons/skull.svg" : "";
			if (kind == "modifier")
			{
				var definition = ModifierCatalog.All.First(modifier => GameStatKeys.ModifierPicked(modifier.Id) == key);
				icon = definition.Icon;
			}

			HistoryMoments.Add(new GameStatMoment(
				Seconds: seconds,
				Kind: kind,
				Label: row.Label,
				Icon: icon
			));
		}

		Values[key] = Get(key) + amount;
	}

	/// <summary>Host only. Level changes retain their exact time, independently of combat buckets.</summary>
	public void RecordLevel(int level)
	{
		if (!TryGetRoundSeconds(out var seconds))
		{
			return;
		}

		LoadHistory(seconds);
		var previousLevel = HistoryLevels.Count > 0 ? HistoryLevels[^1].Value : 1f;
		if (level <= previousLevel)
		{
			Log.Error("Recorded player levels must increase.");
			return;
		}

		HistoryLevels.Add(new GameStatPoint(seconds, level));
	}

	private bool TryGetRoundSeconds(out float seconds)
	{
		seconds = 0f;
		if (!Networking.IsHost)
		{
			Log.Error("Stats must be recorded on the host.");
			return false;
		}

		if (IsRoundOver)
		{
			return false;
		}

		if (!Manager.IsValid() || !Manager.TimelineReady)
		{
			Log.Error("Round stats require an initialized GameManager clock.");
			return false;
		}

		seconds = Manager.ElapsedSeconds;
		return true;
	}

	/// <summary>Host only. Adds to a player's stat.</summary>
	public static void Record(GamePlayer player, string key, float amount = 1f)
	{
		GamePlayerStats stats = player.Stats;
		if (!stats.IsValid())
		{
			Log.Error("GamePlayer requires a GamePlayerStats component.");
			return;
		}

		stats.Add(key, amount);
	}

	/// <summary>Host only. Called for every hit that removed health, including the killing blow.</summary>
	public static void RecordDamage(GameEntity attacker, GameEntity victim, float amount, GameDamageType type, bool wasKill)
	{
		if (victim is GamePlayer playerVictim)
		{
			Record(playerVictim, GameStatKeys.DamageTaken, amount);
			Record(playerVictim, GameStatKeys.DamageTakenByType(type), amount);
			if (wasKill)
			{
				Record(playerVictim, GameStatKeys.Deaths);
			}
		}

		if (victim is GameEnemy enemy && attacker is GamePlayer playerAttacker)
		{
			Record(playerAttacker, GameStatKeys.DamageDealt, amount);
			Record(playerAttacker, GameStatKeys.DamageDealtByType(type), amount);
			Record(playerAttacker, GameStatKeys.DamageDealtToEnemy(enemy.Kind), amount);
			if (enemy.Kind == GameEnemyKind.Boss)
			{
				Record(playerAttacker, GameStatKeys.DamageDealtToBoss, amount);
			}

			if (wasKill)
			{
				Record(playerAttacker, GameStatKeys.Kills);
				Record(playerAttacker, GameStatKeys.KillsByEnemy(enemy.Kind));
			}
		}
	}

	/// <summary>Host only. Tells every client the round is over so the results screen can open.</summary>
	public static void EndRound(Scene scene)
	{
		if (!Networking.IsHost)
		{
			Log.Error("Only the host can finalize round stats.");
			return;
		}

		var manager = scene.GetAllComponents<GameManager>().FirstOrDefault();
		if (!manager.IsValid())
		{
			Log.Error("Round stats require a GameManager to finalize history.");
			return;
		}

		foreach (GamePlayerStats stats in scene.GetAllComponents<GamePlayerStats>())
		{
			if (stats.IsRoundOver)
			{
				continue;
			}

			stats.PublishHistory();
			stats.HistoryDuration = manager.ElapsedSeconds;
			stats.IsRoundOver = true;
		}
	}

	public static bool HasRoundEnded(Scene scene) => scene.GetAllComponents<GamePlayerStats>().Any(x => x.IsRoundOver);
}

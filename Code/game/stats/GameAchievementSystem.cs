using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;
using Sandbox.Services;

/// <summary>Tracks manual achievement evidence on the host and requests unlocks only for the local account.</summary>
public sealed class GameAchievementSystem : GameObjectSystem
{
	private readonly Dictionary<string, float> _nextRequest = new();
	private readonly HashSet<string> _missingDefinitions = new();
	private bool _reportedUnavailable;

	public GameAchievementSystem(Scene scene) : base(scene)
	{
		Listen(
			stage: Stage.FinishFixedUpdate,
			order: 0,
			function: Tick,
			debugName: nameof(GameAchievementSystem)
		);
	}

	private void Tick()
	{
		var manager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		if (!manager.IsValid() || !manager.TimelineReady || manager.Round.RoundId == Guid.Empty)
		{
			return;
		}

		var state = GetState(manager);
		if (Networking.IsHost && state.IsValid())
		{
			UpdateLives(manager, state);
		}

		if (!GameLifetimeStats.IsAvailable)
		{
			if (!_reportedUnavailable)
			{
				_reportedUnavailable = true;
				Log.Info("Platform achievements are unavailable in editor/local packages. No unlock requests will be sent.");
			}

			return;
		}

		var steamId = (ulong)Game.SteamId;
		if (steamId == 0 || Connection.Local == null)
		{
			return;
		}

		var round = manager.Round;
		var hasState = state.IsValid() && state.RoundId == round.RoundId;
		var survived = hasState && state.Lives.TryGetValue(steamId, out var life) && life.Qualified;
		IEnumerable<ulong> rescuers = hasState ? state.Rescuers : Array.Empty<ulong>();
		var awards = GameAchievementRules.ManualAwards(
			steamId: steamId,
			bossDefeated: round.BossDefeated,
			bossParticipants: round.CompletionPlayers,
			survived: survived,
			rescuers: rescuers
		);
		foreach (var ident in awards)
		{
			RequestUnlock(ident: ident);
		}
	}

	private static GameAchievementState GetState(GameManager manager)
	{
		var state = manager.Round.GetComponentInChildren<GameAchievementState>();
		if (state.IsValid() || !Networking.IsHost)
		{
			return state;
		}

		var stateObject = new GameObject(
			parent: manager.Round.GameObject,
			enabled: true,
			name: "Achievement State"
		);
		stateObject.NetworkMode = NetworkMode.Object;
		state = stateObject.AddComponent<GameAchievementState>();
		state.RoundId = manager.Round.RoundId;
		var spawnOptions = new NetworkSpawnOptions
		{
			AlwaysTransmit = true
		};
		if (!stateObject.NetworkSpawn(spawnOptions))
		{
			stateObject.Destroy();
			Log.Error("Failed to network-spawn achievement evidence; manual survival and teammate-revive achievements are unavailable.");
			return null;
		}

		return state;
	}

	private void UpdateLives(GameManager manager, GameAchievementState state)
	{
		var seconds = manager.ElapsedSeconds;
		foreach (var player in Scene.GetAllComponents<GamePlayer>())
		{
			var owner = player.GameObject.Network.Owner;
			if (owner == null || !owner.IsActive || owner.SteamId == 0 || !player.Stats.IsValid())
			{
				continue;
			}

			state.Lives.TryGetValue(owner.SteamId, out var previous);
			var deaths = player.Stats.Get(GameStatKeys.Deaths);
			var current = previous.Advance(
				seconds: seconds,
				deaths: deaths,
				alive: player.Active && !player.IsDead,
				connectionId: owner.Id
			);
			if (current != previous)
			{
				state.Lives[owner.SteamId] = current;
			}
		}
	}

	/// <summary>Called only after a flare successfully revives a different player.</summary>
	public static void RecordRevive(
		Scene scene,
		ulong rescuerSteamId,
		ulong revivedSteamId
	)
	{
		var isTeammateRevive = GameAchievementRules.IsTeammateRevive(
			rescuerSteamId: rescuerSteamId,
			revivedSteamId: revivedSteamId
		);
		if (!Networking.IsHost || !isTeammateRevive)
		{
			Log.Warning("Rejected achievement revive credit without a host and two distinct player accounts.");
			return;
		}

		var manager = scene.GetAllComponents<GameManager>().FirstOrDefault();
		if (!manager.IsValid() || !manager.TimelineReady || manager.State != GameState.InProgress)
		{
			Log.Warning("Cannot record achievement revive credit outside an active round.");
			return;
		}

		var state = GetState(manager);
		if (state.IsValid() && !state.Rescuers.Contains(rescuerSteamId))
		{
			state.Rescuers.Add(rescuerSteamId);
		}
	}

	private void RequestUnlock(string ident)
	{
		var definitions = Achievements.All.Where(achievement => achievement.Name == ident).ToArray();
		if (definitions.Length == 0)
		{
			if (_missingDefinitions.Add(ident))
			{
				Log.Warning($"Platform achievement '{ident}' is not available for '{Game.Ident}'. Check the published package's achievement definitions.");
			}

			return;
		}

		if (definitions[0].IsUnlocked || (_nextRequest.TryGetValue(ident, out var next) && Time.Now < next))
		{
			return;
		}

		Achievements.Unlock(name: ident);
		_nextRequest[ident] = Time.Now + 30f;
		Log.Info($"Requested platform achievement '{ident}'. Platform confirmation is required before it is considered unlocked.");
	}
}

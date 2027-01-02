using Sandbox;

public sealed class GameBossEvent : Component, IGameEventAction
{
	public bool TryStart()
	{
		var manager = GetComponent<GameManager>();
		if (!Networking.IsHost || !manager.IsValid() || manager.State != GameState.InProgress)
		{
			Log.Error("Boss events require the host and an active round.");
			return false;
		}

		var round = manager.Round;
		if (manager.Mode != GameMode.Survival)
		{
			return false;
		}

		if (round.BossSpawned)
		{
			Log.Error("The match boss has already spawned.");
			return false;
		}

		var spawner = Scene.GetAllComponents<GameEnemySpawner>().FirstOrDefault(item => item.Active);
		if (!spawner.IsValid())
		{
			Log.Error("Boss events require an active EnemySpawner.");
			return false;
		}

		var boss = spawner.SpawnBoss();
		if (!boss.IsValid())
		{
			Log.Error("The boss event could not spawn the match boss.");
			return false;
		}

		round.Boss = boss;
		round.BossSpawned = true;
		GameSounds.Broadcast(path: GameSounds.BossArrive, position: boss.WorldPosition);
		return true;
	}
}

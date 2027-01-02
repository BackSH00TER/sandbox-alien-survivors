using Sandbox;
using Sandbox.Navigation;

/// <summary>Places one stranded survivor through the shared event scheduler and clear-ground placement.</summary>
public sealed class GameRescueSurvivorEvent : Component, IGameEventAction
{
	[Property, Description("Rescued survivors can be killed by enemies. Downed survivors are always protected. Copied at spawn.")] public bool CanDie { get; set; } = true;
	[Property, Range(1f, 1000f)] public float SurvivorHealth { get; set; } = 100f;
	private bool _placementFailureLogged;

	public bool TryStart()
	{
		var manager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		if (!Networking.IsHost || !manager.IsValid() || manager.State != GameState.InProgress)
		{
			Log.Error("Rescue events require the host and an active round.");
			return false;
		}

		if (!float.IsFinite(SurvivorHealth) || SurvivorHealth <= 0f)
		{
			Log.Error("Rescue events require finite positive survivor health.");
			return false;
		}

		var spawner = Scene.GetAllComponents<GameCrateSpawner>().FirstOrDefault(item => item.Active);
		var player = Scene.GetAllComponents<GamePlayer>().FirstOrDefault(item => item.Active && !item.IsDead);
		if (!spawner.IsValid() || !player.IsValid() || !Scene.NavMesh.IsEnabled)
		{
			LogPlacementFailure();
			return false;
		}

		var weapons = new[]
		{
			ResourceLibrary.Get<GameWeaponDefinition>("weapons/pistol.weapon"),
			spawner.Rifle,
			spawner.Shotgun
		};
		if (weapons.Any(weapon => weapon == null || !weapon.Validate()))
		{
			Log.Error("Rescue events require valid pistol, rifle and shotgun resources.");
			return false;
		}

		for (var attempt = 0; attempt < 8; attempt++)
		{
			if (!spawner.TryFindPosition(out var position))
			{
				break;
			}

			if (manager.Mode == GameMode.Extraction && (!manager.Extraction.IsValid()
				|| !manager.Extraction.CanPlaceSurvivor(position)))
			{
				continue;
			}

			if (!GameSurvivor.TryGroundedSpawnPosition(candidate: position, position: out var grounded))
			{
				continue;
			}

			var path = Scene.NavMesh.CalculatePath(new CalculatePathRequest
			{
				Start = position,
				Target = player.WorldPosition
			});
			if (path.Status != NavMeshPathStatus.Complete || path.Points.Count == 0
				|| (path.Points[0].Position - position).LengthSquared > 32f * 32f)
			{
				continue;
			}

			var weaponIndex = Game.Random.Int(0, weapons.Length - 1);
			var survivor = GameSurvivor.Spawn(
				position: grounded,
				weapon: weapons[weaponIndex],
				canDie: CanDie,
				health: SurvivorHealth
			);
			if (!survivor.IsValid())
			{
				return false;
			}

			_placementFailureLogged = false;
			return true;
		}

		LogPlacementFailure();
		return false;
	}

	private void LogPlacementFailure()
	{
		if (!_placementFailureLogged)
		{
			Log.Warning("Rescue event needs clear reachable ground and, in Extraction, separated objective sites; the scheduler will retry.");
			_placementFailureLogged = true;
		}
	}
}

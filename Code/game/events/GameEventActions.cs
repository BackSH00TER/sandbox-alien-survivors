using Sandbox;
using System.Collections.Generic;

public interface IGameEventAction
{
	bool TryStart();
}

/// <summary>Runtime action registration, separate from scheduling and the round manager.</summary>
public static class GameEventActions
{
	public static IReadOnlyDictionary<GameEventKind, IGameEventAction> Create(GameObject owner)
	{
		var weather = owner.GetOrAddComponent<GameWeather>();
		return new Dictionary<GameEventKind, IGameEventAction>
		{
			[GameEventKind.Dropship] = owner.GetOrAddComponent<GameDropshipEvent>(),
			[GameEventKind.WeaponAirdrop] = owner.GetOrAddComponent<GameWeaponAirdropEvent>(),
			[GameEventKind.Boss] = owner.GetOrAddComponent<GameBossEvent>(),
			[GameEventKind.ThickFog] = owner.GetOrAddComponent<GameFog>(),
			[GameEventKind.Rain] = new WeatherAction(weather, GameEventKind.Rain),
			[GameEventKind.Wind] = new WeatherAction(weather, GameEventKind.Wind)
		};
	}

	private sealed class WeatherAction(GameWeather weather, GameEventKind kind) : IGameEventAction
	{
		public bool TryStart()
		{
			return weather.TryStart(kind);
		}
	}
}

using Sandbox;

public interface IGameArmedPawn
{
	PlayerController Controller { get; }
	GameWeaponDefinition EquippedWeapon { get; }
	bool IsDead { get; }
}

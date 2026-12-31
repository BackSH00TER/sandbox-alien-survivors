using Sandbox;

/// <summary>What a departed player gets back when they rejoin the round, such as after the host changes.</summary>
public sealed class GamePlayerRecord
{
	public TimeSince SinceLeft { get; init; } = 0f;
	public GameWeaponDefinition Weapon { get; init; }
	public float MaxHealth { get; init; }
	public float Health { get; init; }
	public int Armor { get; init; }
	public float BloodOffset { get; init; }
	public int Level { get; init; }
	public int Experience { get; init; }
	public int RerollDice { get; init; }
	public int FragGrenades { get; init; }
	public int StickyGrenades { get; init; }
	public int PendingModifierChoices { get; init; }
	public List<GameModifier> ModifierOptions { get; init; } = new();
	public int AttackSpeedStacks { get; init; }
	public int VitalityStacks { get; init; }
	public int ForceFieldHits { get; init; }
	public float ForceFieldRechargeRemaining { get; init; }
	public int ForceFieldCapacity { get; init; } = 3;
	public float ForceFieldRechargeSeconds { get; init; } = 8f;
	public Dictionary<GameModifier, int> EffectModifierStacks { get; init; } = new();
}

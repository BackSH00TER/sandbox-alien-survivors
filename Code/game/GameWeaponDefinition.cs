using Sandbox;

public enum GameWeaponAttack
{
	Projectile = 0,
	Melee = 1
}

/// <summary>Base weapon stats; player modifiers are applied without changing the shared resource.</summary>
[AssetType(Name = "Weapon", Extension = "weapon", Category = "weapons")]
public sealed partial class GameWeaponDefinition : GameResource
{
	[Property] public string DisplayName { get; set; } = "Pistol";
	[Property, Description("Projectile weapons fire bullets. Melee weapons hit everything within an arc in front of the player.")] public GameWeaponAttack Attack { get; set; }
	[Property, Group("Melee"), Range(1f, 360f), Description("Total angle of the swing. Bonus bullets widen it.")] public float SwingDegrees { get; set; } = 130f;
	[Property, Group("Melee"), Range(1, 32), Description("Most targets one swing can hit, nearest first. Bonus bullets and piercing add more.")] public int SwingTargets { get; set; } = 4;
	[Property, Range(0.1f, 20f)] public float FireRate { get; set; } = 1f;
	[Property, Range(1, 32)] public int BulletsPerShot { get; set; } = 1;
	[Property, Range(0f, 180f), Description("Total angle of an evenly spaced multi-bullet fan. Bonus bullets widen it. A single bullet fires straight.")] public float SpreadDegrees { get; set; } = 0f;
	[Property, Range(1f, 1000f)] public float Damage { get; set; } = 10f;
	[Property, Range(1f, 10000f)] public float Range { get; set; } = 600f;
	[Property, Range(1f, 10000f)] public float ProjectileSpeed { get; set; } = 450f;
	[Property, Range(0.1f, 16f)] public float ProjectileRadius { get; set; } = 2f;
	[Property, Range(0f, 3f), Description("Strength of the visual kick on each shot. Does not affect accuracy.")] public float Recoil { get; set; } = 1f;
	[Property] public Sandbox.Citizen.CitizenAnimationHelper.HoldTypes HoldType { get; set; }
		= Sandbox.Citizen.CitizenAnimationHelper.HoldTypes.Pistol;
	[Property, Description("Played for everyone each time the weapon fires.")] public SoundEvent FireSound { get; set; }
	[Property, Description("Optional model facing +X, with a muzzle attachment for bullet and laser origin. Aim direction is independent of model animation. Leave empty for a prototype model matching the hold type.")] public Model WorldModel { get; set; }
	[Property, Description("Weapon transform relative to the character's hold_R palm anchor, where +X points down the barrel and +Z is up. Offset the model so its grip sits on the anchor.")] public Transform HoldOffset { get; set; } = Transform.Zero;

	public bool Validate()
	{
		if (string.IsNullOrWhiteSpace(DisplayName)
			|| !float.IsFinite(FireRate) || FireRate <= 0f
			|| BulletsPerShot < 1 || BulletsPerShot > 32
			|| !float.IsFinite(SpreadDegrees) || SpreadDegrees < 0f || SpreadDegrees > 180f
			|| !float.IsFinite(Damage) || Damage <= 0f
			|| !float.IsFinite(Range) || Range <= 0f
			|| !float.IsFinite(ProjectileSpeed) || ProjectileSpeed <= 0f
			|| !float.IsFinite(ProjectileRadius) || ProjectileRadius <= 0f
			|| !float.IsFinite(Recoil) || Recoil < 0f
			|| !System.Enum.IsDefined(Attack)
			|| !float.IsFinite(SwingDegrees) || SwingDegrees <= 0f || SwingDegrees > 360f
			|| SwingTargets < 1)
		{
			Log.Error($"Weapon '{ResourcePath}' has invalid firing stats.");
			return false;
		}

		return true;
	}
}

using System;
using Sandbox;

/// <summary>Plays sound effects on this peer, limiting repeats so a large horde stays readable.</summary>
public static class GameSounds
{
	public const string EnemyHit = "sounds/enemy_hit.sound";
	public const string EnemyDeath = "sounds/enemy_death.sound";
	public const string EnemyPunch = "sounds/enemy_punch.sound";
	public const string BossArrive = "sounds/boss_arrive.sound";
	public const string BossSlam = "sounds/boss_slam.sound";
	public const string PlayerHurt = "sounds/player_hurt.sound";
	public const string PlayerDeath = "sounds/player_death.sound";
	public const string PlayerRevive = "sounds/player_revive.sound";
	public const string Explosion = "sounds/explosion.sound";
	public const string PlasmaRupture = "sounds/plasma_rupture.sound";
	public const string GrenadeThrow = "sounds/grenade_throw.sound";
	public const string GrenadeBounce = "sounds/grenade_bounce.sound";
	public const string GrenadeStick = "sounds/grenade_stick.sound";
	public const string CrateBreak = "sounds/crate_break.sound";
	public const string CrateHit = "sounds/crate_hit.sound";
	public const string FlareLaunch = "sounds/flare_launch.sound";
	public const string FlareSizzle = "sounds/flare_sizzle.sound";
	public const string FireIgnite = "sounds/fire_ignite.sound";
	public const string ElectricShock = "sounds/electric_shock.sound";
	public const string CrateFall = "sounds/crate_fall.sound";
	public const string CrateLand = "sounds/crate_land.sound";
	public const string LootPickup = "sounds/loot_pickup.sound";
	public const string ExperiencePickup = "sounds/xp_pickup.sound";
	public const string LevelUp = "sounds/level_up.sound";
	public const string RoundWon = "sounds/round_won.sound";
	public const string RoundLost = "sounds/round_lost.sound";
	public const string Click = "sounds/ui_click.sound";

	private const float MinimumRepeatSeconds = 0.05f;
	// Half the fastest attack interval, so small timing differences do not drop real shots.
	private const float MinimumAttackRepeatSeconds = 0.025f;
	private static readonly SoundThrottle Throttle = new(MinimumRepeatSeconds);
	private static readonly SoundThrottle AttackThrottle = new(MinimumAttackRepeatSeconds);

	/// <summary>Play a sound on this peer only. Sounds authored as UI ignore the position.</summary>
	public static void Play(string path, Vector3 position = default)
	{
		if (Throttle.TryPlay(path, RealTime.Now))
		{
			Sound.Play(path, position);
		}
	}

	/// <summary>Play a weapon attack on this peer only. Each attacker is limited separately, so players cannot silence each other.</summary>
	public static void PlayAttack(
		string path,
		Vector3 position,
		Guid attackerId
	)
	{
		var canPlay = AttackThrottle.TryPlay(
			sound: path,
			now: RealTime.Now,
			source: attackerId
		);
		if (canPlay)
		{
			Sound.Play(path, position);
		}
	}

	/// <summary>Host only. Play a sound for everyone, for moments the clients cannot see happen themselves.</summary>
	[Rpc.Broadcast(NetFlags.HostOnly)]
	public static void Broadcast(string path, Vector3 position)
	{
		Play(path: path, position: position);
	}
}

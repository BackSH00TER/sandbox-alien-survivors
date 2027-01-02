using System;
using System.IO;
using System.Text.Json;

internal static class SoundTests
{
	public static void Throttle()
	{
		var throttle = new SoundThrottle(minimumInterval: 0.05f);
		Check(throttle.TryPlay(sound: "hit", now: 1f), "The first play must be heard.");
		Check(!throttle.TryPlay(sound: "hit", now: 1.02f), "An immediate repeat must be dropped.");
		Check(throttle.TryPlay(sound: "death", now: 1.02f), "Different sounds must not limit each other.");
		Check(throttle.TryPlay(sound: "hit", now: 1.06f), "Dropped repeats must not extend the limit.");
		Check(throttle.TryPlay(sound: "hit", now: 0f), "A restarted clock must not mute sounds.");
	}

	public static void ThrottleSources()
	{
		var throttle = new SoundThrottle(minimumInterval: 0.025f);
		var firstPlayer = Guid.NewGuid();
		var secondPlayer = Guid.NewGuid();
		var firstShot = throttle.TryPlay(
			sound: "rifle",
			now: 1f,
			source: firstPlayer
		);
		var otherPlayerShot = throttle.TryPlay(
			sound: "rifle",
			now: 1f,
			source: secondPlayer
		);
		var earlyNextShot = throttle.TryPlay(
			sound: "rifle",
			now: 1.04f,
			source: firstPlayer
		);
		var duplicateShot = throttle.TryPlay(
			sound: "rifle",
			now: 1.05f,
			source: firstPlayer
		);
		Check(firstShot, "The first shot must be heard.");
		Check(otherPlayerShot, "Players firing the same weapon must not silence each other.");
		Check(earlyNextShot, "A maximum fire rate shot arriving slightly early must be heard.");
		Check(!duplicateShot, "An immediate repeat from one player must be dropped.");
	}

	public static void CoverageContracts()
	{
		var crate = ReadSource("GameSupplyCrate.cs");
		var damageStart = crate.IndexOf("protected override void OnHealthDamaged", StringComparison.Ordinal);
		var breakStart = crate.IndexOf("protected override void OnHealthDepleted", StringComparison.Ordinal);
		Check(damageStart >= 0 && breakStart > damageStart, "Crate damage and break must have separate hooks.");
		var damage = crate[damageStart..breakStart];
		Check(damage.Contains("if (!isKill)", StringComparison.Ordinal)
			&& damage.Contains("GameSounds.Broadcast(path: GameSounds.CrateHit", StringComparison.Ordinal),
			"Only surviving crate hits broadcast impact; lethal hits must not also play impact.");

		var flare = ReadSource("GameReviveFlare.cs");
		Check(flare.IndexOf("GameSounds.FlareLaunch", StringComparison.Ordinal)
			> flare.IndexOf("if (!obj.NetworkSpawn())", StringComparison.Ordinal),
			"Flare launch must follow successful authoritative spawning.");
		Check(flare.Contains("_sizzle == null || _sizzle.Finished", StringComparison.Ordinal)
			&& flare.Contains("_sizzle.Volume = _sizzleVolume * Brightness", StringComparison.Ordinal),
			"Flare sizzle must not overlap its own clips or override authored volume.");
		foreach (var hook in new[] { "OnDisabled()", "OnDestroy()" })
		{
			var start = flare.IndexOf(hook, StringComparison.Ordinal);
			var stop = start >= 0 ? flare[start..].IndexOf("StopSizzle();", StringComparison.Ordinal) : -1;
			Check(stop >= 0 && stop < 100,
				$"Flare {hook} must stop its owned sound.");
		}
		Check(flare.Contains("Remaining <= 0f", StringComparison.Ordinal)
			&& flare.Contains("_manager.State != GameState.InProgress", StringComparison.Ordinal),
			"Expiry and round end must stop sizzling without replaying launch.");

		var entity = ReadSource("GameEntity.cs");
		var ignition = entity.IndexOf("GameSounds.FireIgnite", StringComparison.Ordinal);
		var firstStack = entity.IndexOf("if (_damageEffects.Count(settings.Type, Time.Now) == 0)", StringComparison.Ordinal);
		Check(firstStack >= 0, "The initial live-stack guard must exist.");
		var application = entity.IndexOf(
			value: "_damageEffects.Apply",
			startIndex: firstStack,
			comparisonType: StringComparison.Ordinal
		);
		Check(ignition > firstStack && ignition < application,
			"Fire sound belongs to initial application, not every stack or damage tick.");
		var player = ReadSource("GamePlayer.cs");
		Check(player.Contains("GameSounds.PlayAttack(", StringComparison.Ordinal)
			&& player.Contains("attackerId: GameObject.Id", StringComparison.Ordinal),
			"Weapon audio must retain the multiplayer per-attacker rapid-fire path.");
	}

	public static void SourceResources()
	{
		var assets = Path.Combine(AppContext.BaseDirectory, "SoundAssets");
		foreach (var name in new[] { "crate_hit", "flare_launch", "flare_sizzle", "fire_ignite", "electric_shock", "rifle_report", "shotgun_report" })
		{
			var eventPath = Path.Combine(assets, $"{name}.sound");
			var eventJson = File.ReadAllText(eventPath);
			using var document = JsonDocument.Parse(eventJson);
			var sound = document.RootElement;
			Check(!sound.GetProperty("UI").GetBoolean() && sound.GetProperty("DistanceAttenuation").GetBoolean(),
				$"{name} must remain spatial, not global UI audio.");
			foreach (var source in sound.GetProperty("Sounds").EnumerateArray())
			{
				var sourcePath = source.GetString();
				var waveform = Path.GetFileNameWithoutExtension(sourcePath) + ".wav";
				var waveformPath = Path.Combine(assets, waveform);
				var bytes = File.ReadAllBytes(waveformPath);
				Check(bytes.Length > 44 && BitConverter.ToInt32(bytes, 24) == 44100,
					$"{name} needs actual nonempty 44.1 kHz source audio, not a dangling reference.");
				var peak = 0;
				for (var offset = 44; offset < bytes.Length - 1; offset += 2)
				{
					var sample = BitConverter.ToInt16(bytes, offset);
					peak = Math.Max(peak, Math.Abs((int)sample));
				}

				Check(peak > 10000, $"{name} must contain a real signal, not silent PCM.");
			}
		}

		var riflePath = Path.Combine(assets, "rifle_report.wav");
		var shotgunPath = Path.Combine(assets, "shotgun_report.wav");
		var pistolPath = Path.Combine(assets, "gunshot.wav");
		var rifle = File.ReadAllBytes(riflePath);
		var shotgun = File.ReadAllBytes(shotgunPath);
		var pistol = File.ReadAllBytes(pistolPath);
		Check(!rifle.AsSpan().SequenceEqual(pistol) && !shotgun.AsSpan().SequenceEqual(pistol),
			"Different guns need different source waveforms, not only volume aliases.");
		Check(shotgun.Length > rifle.Length * 2, "Shotgun tail must be meaningfully longer than the rifle's short crack.");
		foreach (var weaponName in new[] { "rifle", "shotgun" })
		{
			var weaponPath = Path.Combine(assets, $"{weaponName}.weapon");
			var weaponJson = File.ReadAllText(weaponPath);
			using var weapon = JsonDocument.Parse(weaponJson);
			var firePath = weapon.RootElement.GetProperty("FireSound").GetString();
			var eventPath = Path.Combine(assets, Path.GetFileName(firePath));
			var eventJson = File.ReadAllText(eventPath);
			using var soundEvent = JsonDocument.Parse(eventJson);
			var source = soundEvent.RootElement.GetProperty("Sounds")[0].GetString();
			Check(source != "sounds/gunshot.vsnd", $"{weaponName} must actually select its distinct waveform in the shipped weapon resource.");
		}
	}

	private static string ReadSource(string name)
	{
		var path = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "SoundSources",
			path3: name
		);
		return File.ReadAllText(path);
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

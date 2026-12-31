using System;
using System.IO;
using System.Linq;
using System.Text.Json;

internal static class ExplosionTests
{
	internal static void Catalog()
	{
		var definition = DamageEffectCatalog.Get(GameDamageType.Explosive);
		var settings = definition.Resolve(_ => 0);
		Check(!definition.Unlock.HasValue, "Enemy explosions must not have a player unlock.");
		Check(settings.IsExplosion && !settings.IsInstant && !settings.IsTimed,
			"An explosion must be distinct from an instant chain or timed stack.");
		Check(settings.Duration == 1.5f && settings.BlastRadius == 100f && settings.InstantDamage == 40f,
			"Explosion defaults must provide a short warning without changing radius or blast damage.");
		Check(settings.ApplicationChance == 1f && settings.DamagePerSecond == 0f && settings.MaxStacks == 1,
			"Death explosions are guaranteed single blasts, not damage-over-time.");
		Check(settings.SpreadChance == 0f && settings.SpreadRadius == 0f
			&& settings.ChainChance == 0f && settings.MaxChains == 0 && settings.ChainRadius == 0f,
			"Explosions must not inherit spread or chaining.");
		Check(!ModifierCatalog.All.Any(modifier => modifier.EffectType == GameDamageType.Explosive),
			"The enemy-only refactor must not introduce explosion upgrades.");

		var physical = DamageEffectCatalog.Roll(
			getModifierPickCount: _ => 0,
			random: () => throw new InvalidOperationException("No unlocks must consume no random rolls.")
		);
		Check(physical == null, "Enemy explosion availability must not unlock player effects.");
		foreach (var draw in new[] { 0f, 0.4999f, 0.5f, 1f })
		{
			var calls = 0;
			var rolled = DamageEffectCatalog.Roll(
				getModifierPickCount: id => id >= GameModifier.PlasmaRounds ? 0 : 8,
				random: () =>
				{
					calls++;
					return draw;
				}
			);
			var expected = draw < 0.5f ? GameDamageType.Fire : GameDamageType.Electricity;
			Check(rolled.Type == expected, "Adding an enemy effect must preserve exact 50/50 fire/shock boundaries.");
			Check(calls == 1, "Guaranteed fire/shock applications must still consume only the selection roll.");
		}

		var upgraded = definition.Resolve(_ => 8);
		Check(upgraded.Duration == settings.Duration && upgraded.BlastRadius == settings.BlastRadius
			&& upgraded.InstantDamage == settings.InstantDamage,
			"Player upgrades must not alter enemy explosion settings.");
		var immediate = Settings(fuse: 0f);
		Check(immediate.IsExplosion && immediate.Duration == 0f, "An explosion may have a zero-duration fuse.");
	}

	internal static void EnemyTiming()
	{
		var path = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "EnemyPrefabs",
			path3: "game_enemy_exploding.prefab"
		);
		var json = File.ReadAllText(path);
		using var document = JsonDocument.Parse(json);
		var components = document.RootElement.GetProperty("RootObject").GetProperty("Components");
		var enemy = components.EnumerateArray()
			.Single(component => component.GetProperty("__type").GetString() == "GameEnemyExploding");
		var fuse = enemy.GetProperty("FuseDuration").GetSingle();
		Check(fuse == 1.5f && fuse == DamageEffectCatalog.DefaultExplosionFuseDuration,
			"The shipped enemy's serialized fuse must match the responsive catalog default.");
		Check(enemy.GetProperty("BlastRadius").GetSingle() == 100f
			&& enemy.GetProperty("BlastDamage").GetSingle() == 40f,
			"Shortening the enemy warning must preserve blast range and damage.");
	}

	internal static void Lifecycle()
	{
		var effect = ReadSource("GameExplosionEffect.cs");
		var enemy = ReadSource("GameEnemy.cs");
		var explodingEnemy = ReadSource("GameEnemyExploding.cs");
		var beginDeath = MethodBody(
			source: enemy,
			start: "protected void BeginDeath(",
			end: "private void PrepareDeath("
		);
		Check(beginDeath.Contains("ConfigureCorpse(corpse: GameObject);", StringComparison.Ordinal)
			&& !beginDeath.Contains("Sequence.Duration", StringComparison.Ordinal),
			"Death must arm the explosion immediately, not wait for the death animation.");
		Check(explodingEnemy.Contains("protected override bool CorpseDestroyedByEffect => true;", StringComparison.Ordinal)
			&& explodingEnemy.Contains("duration: FuseDuration,", StringComparison.Ordinal)
			&& explodingEnemy.Contains("destroyOriginAfterExplosion: true", StringComparison.Ordinal),
			"The explosion must use the authored fuse and own corpse removal, even during death animation.");

		var start = MethodBody(
			source: effect,
			start: "protected override void OnStart()",
			end: "protected override void OnUpdate()"
		);
		Check(start.Contains("if (Networking.IsHost && !IsProxy)", StringComparison.Ordinal)
			&& start.Contains("DetonationTime = Time.Now + System.MathF.Max(0.1f, FuseDuration);", StringComparison.Ordinal),
			"The host must arm once with at least a short warning, independent of animation.");

		var fixedUpdate = MethodBody(
			source: effect,
			start: "protected override void OnFixedUpdate()",
			end: "private void Finish()"
		);
		var authorityGuard = fixedUpdate.IndexOf("if (!Networking.IsHost || IsProxy)", StringComparison.Ordinal);
		var roundEndGuard = fixedUpdate.IndexOf("gameManager.State != GameState.InProgress", StringComparison.Ordinal);
		var explodedGuard = fixedUpdate.IndexOf("if (HasExploded)", StringComparison.Ordinal);
		var fuseGuard = fixedUpdate.IndexOf("if (Time.Now < DetonationTime)", StringComparison.Ordinal);
		var markExploded = fixedUpdate.IndexOf("HasExploded = true;", StringComparison.Ordinal);
		var applyDamage = fixedUpdate.IndexOf("ApplyBlastDamage();", StringComparison.Ordinal);
		Check(authorityGuard >= 0 && roundEndGuard > authorityGuard && explodedGuard > roundEndGuard
			&& fuseGuard > explodedGuard && markExploded > fuseGuard && applyDamage > markExploded,
			"Only the host may blast, after round-end, single-shot and fuse guards, marking detonation before damage.");
		Check(fixedUpdate.Contains("ExplosionTime + BlastVisualDuration", StringComparison.Ordinal)
			&& effect.Contains("private const float BlastVisualDuration = 0.4f;", StringComparison.Ordinal),
			"The blast must keep its existing brief visual lifetime before corpse cleanup.");
	}

	internal static void Invalid()
	{
		foreach (var invalid in new[] { -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
		{
			Reject<ArgumentOutOfRangeException>(() => Settings(fuse: invalid));
			Reject<ArgumentOutOfRangeException>(() => Settings(radius: invalid));
			Reject<ArgumentOutOfRangeException>(() => Settings(damage: invalid));
		}

		Reject<ArgumentOutOfRangeException>(() => Settings(radius: 0f));
		Reject<ArgumentOutOfRangeException>(() => Settings(damage: 0f));
		Reject<ArgumentOutOfRangeException>(() => Settings(dps: 1f));
		Reject<ArgumentOutOfRangeException>(() => Settings(maxStacks: 2));
		Reject<ArgumentOutOfRangeException>(() => Settings(spreadChance: 0.1f));
		Reject<ArgumentOutOfRangeException>(() => Settings(spreadRadius: 10f));
		Reject<ArgumentOutOfRangeException>(() => Settings(chainChance: 0.1f));
		Reject<ArgumentOutOfRangeException>(() => Settings(maxChains: 1));
		Reject<ArgumentOutOfRangeException>(() => Settings(chainRadius: 10f));
		Reject<ArgumentOutOfRangeException>(() => Settings(type: GameDamageType.Fire));

		var settings = Settings();
		var effects = new TimedDamageEffects<string>();
		Reject<ArgumentException>(() => effects.Apply(
			settings: settings,
			source: "exploder",
			now: 0f
		));
		Check(effects.Stacks.Count == 0, "An explosion must never enter the timed damage queue.");
		Reject<ArgumentException>(() => DamageEffectChain.Apply(
			initialTarget: "enemy",
			settings: settings,
			canHit: _ => true,
			findNext: (_, _) => null,
			hit: (_, _) => throw new InvalidOperationException("An explosion must not deal chain damage."),
			random: () => throw new InvalidOperationException("An explosion must not roll chains.")
		));
	}

	private static DamageEffectSettings Settings(
		float fuse = DamageEffectCatalog.DefaultExplosionFuseDuration,
		float radius = 100f,
		float damage = 40f,
		float dps = 0f,
		int maxStacks = 1,
		float spreadChance = 0f,
		float spreadRadius = 0f,
		float chainChance = 0f,
		int maxChains = 0,
		float chainRadius = 0f,
		GameDamageType type = GameDamageType.Explosive
	)
	{
		return new DamageEffectSettings(
			type: type,
			applicationChance: 1f,
			duration: fuse,
			damagePerSecond: dps,
			maxStacks: maxStacks,
			spreadChance: spreadChance,
			spreadRadius: spreadRadius,
			instantDamage: damage,
			chainChance: chainChance,
			maxChains: maxChains,
			chainRadius: chainRadius,
			blastRadius: radius
		);
	}

	private static string ReadSource(string fileName)
	{
		var path = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "ExplosionSources",
			path3: fileName
		);
		return File.ReadAllText(path);
	}

	private static string MethodBody(
		string source,
		string start,
		string end
	)
	{
		var startIndex = source.IndexOf(start, StringComparison.Ordinal);
		Check(startIndex >= 0, "The expected explosion lifecycle method must exist.");
		var endIndex = source.IndexOf(
			value: end,
			startIndex: startIndex + start.Length,
			comparisonType: StringComparison.Ordinal
		);
		Check(endIndex > startIndex, "The expected explosion lifecycle method boundary must exist.");
		return source[startIndex..endIndex];
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}

	private static void Reject<TException>(Action action) where TException : Exception
	{
		try
		{
			action();
		}
		catch (TException)
		{
			return;
		}

		throw new InvalidOperationException($"Expected {typeof(TException).Name}.");
	}
}

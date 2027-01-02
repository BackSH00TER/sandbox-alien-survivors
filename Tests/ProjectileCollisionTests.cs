using System;
using System.IO;
using System.Text.RegularExpressions;

internal static class ProjectileCollisionTests
{
	internal static void SplashDispatch()
	{
		var hit = ReadSource("GameBulletHit.cs");
		var player = ReadSource("GamePlayer.cs");
		var visual = ReadSource("GameSplashVisual.cs");
		var authority = hit.IndexOf("if (!Networking.IsHost)", StringComparison.Ordinal);
		var capture = hit.IndexOf("var splashPosition = target.WorldPosition;", StringComparison.Ordinal);
		var direct = hit.IndexOf("target.TakeDamage(", StringComparison.Ordinal);
		var dispatch = hit.IndexOf("shooter.PlaySplash(splashPosition);", StringComparison.Ordinal);
		Check(authority >= 0 && capture > authority && direct > capture && dispatch > direct,
			"The host must capture the impact before death and dispatch a visible splash for the accepted hit.");
		var dispatches = Regex.Matches(hit, @"shooter\.PlaySplash\(");
		Check(dispatches.Count == 1
			&& player.Contains("[Rpc.Broadcast(NetFlags.HostOnly)]\r\n\tinternal void PlaySplash(", StringComparison.Ordinal),
			"Exactly one host-only broadcast must drive splash; clients must not also predict the visual.");
		Check(hit.Contains("enemy == initialTarget", StringComparison.Ordinal)
			&& hit.Contains("GameEntity.HasEffectLineOfSight(", StringComparison.Ordinal)
			&& hit.Contains("type: GameDamageType.Explosive,", StringComparison.Ordinal),
			"Splash must exclude the direct victim, respect walls and retain explosive resistance handling.");
		var secondaryStart = hit.IndexOf("private static void ApplySplash(", StringComparison.Ordinal);
		var secondary = hit[secondaryStart..];
		Check(!secondary.Contains("ApplyDamageEffect(", StringComparison.Ordinal)
			&& !secondary.Contains("ReportBulletHit(", StringComparison.Ordinal)
			&& !secondary.Contains("PlaySplash(", StringComparison.Ordinal),
			"Secondary damage must not recursively spawn splashes, effects or chains.");
		Check(visual.Contains("GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved", StringComparison.Ordinal)
			&& visual.Contains("age >= Lifetime", StringComparison.Ordinal)
			&& visual.Contains("manager.State != GameState.InProgress", StringComparison.Ordinal)
			&& visual.Contains("root.AddComponent<LineRenderer>()", StringComparison.Ordinal)
			&& visual.Contains("root.AddComponent<PointLight>()", StringComparison.Ordinal),
			"The actual visual must render, expire and clear at round end without network replay.");
	}

	// Source contracts cover trace setup without loading the engine's native physics runtime.
	internal static void Filters()
	{
		var source = ReadSource();
		var traceStart = source.IndexOf("private SceneTrace CreateCollisionTrace()", StringComparison.Ordinal);
		var traceEnd = source.IndexOf("private bool CanDamageTarget(", StringComparison.Ordinal);
		Check(traceStart >= 0 && traceEnd > traceStart, "The shared projectile collision trace must exist.");
		var trace = source[traceStart..traceEnd];
		var expected = """
			private SceneTrace CreateCollisionTrace()
			{
				var trace = Scene.Trace.IgnoreGameObjectHierarchy(GameObject);
				if (_piercing)
				{
					trace = trace.WithoutTags(GameEntity.EnemyRagdollCollisionTag);
				}
				foreach (var hitObject in _hitObjects)
				{
					if (hitObject.IsValid())
					{
						trace = trace.IgnoreGameObjectHierarchy(hitObject);
					}
				}
				if (IsEnemyProjectile)
				{
					foreach (var enemy in Scene.GetAllComponents<GameEnemy>())
					{
						trace = trace.IgnoreGameObjectHierarchy(enemy.GameObject);
					}
				}
				else
				{
					trace = trace.WithoutTags(GameEntity.PlayerCollisionTag).UseHitboxes();
					trace = trace.WithoutTags(GameEntity.SurvivorCollisionTag);
				}
				return trace;
			}
			""";
		var actualContract = Normalize(trace);
		var expectedContract = Normalize(expected);
		Check(actualContract == expectedContract,
			"Player shots must exclude the player physics tag without enumerating players or gating on health or piercing. "
			+ "World, enemy, crate and dropship collision must remain enabled for player shots; enemy shots must still collide with players. "
			+ "Only piercing shots may ignore enemy ragdolls and previously pierced targets.");
	}

	internal static void PlayerCollisionTags()
	{
		var playerSource = ReadSource("GamePlayer.cs");
		var playerContract = Normalize(playerSource);
		Require(
			contract: playerContract,
			expected: """
				protected override void OnStart()
				{
					base.OnStart();
					var playerRigidbody = Controller.Body;
					if (!AddCollisionTag(playerRigidbody, PlayerCollisionTag))
					{
						Log.Error("Game player requires physics shapes to assign its collision tag.");
					}
				""",
			message: "Every player must tag its controller physics shapes at startup, including players joining after a shot."
		);
		var entitySource = ReadSource("GameEntity.cs");
		var entityContract = Normalize(entitySource);
		Require(
			contract: entityContract,
			expected: """
				internal const string PlayerCollisionTag = "alien_survivors_player";
				""",
			message: "The player collision filter must use the shared player tag."
		);
		Require(
			contract: entityContract,
			expected: """
				var body = rigidbody.PhysicsBody;
				if (!body.IsValid)
				{
					return false;
				}
				var shapeCount = 0;
				foreach (var shape in body.Shapes)
				{
					shape.Tags.Add(tag);
					shapeCount++;
				}
				return shapeCount > 0;
				""",
			message: "The collision tag must reach every controller physics shape, including child colliders."
		);
	}

	internal static void SharedSweeps()
	{
		var source = ReadSource();
		var contract = Normalize(source);
		var companionStart = source.IndexOf("public static void SpawnCompanion(", StringComparison.Ordinal);
		var alliedStart = source.IndexOf("public static void SpawnAlly(", StringComparison.Ordinal);
		Check(companionStart >= 0 && alliedStart > companionStart, "Companion shots must retain their typed recruitment guard.");
		var companionSpawn = source[companionStart..alliedStart];
		Check(companionSpawn.Contains("!shooter.IsRecruited", StringComparison.Ordinal)
			&& companionSpawn.Contains("shooter.IsDead", StringComparison.Ordinal)
			&& companionSpawn.Contains("SpawnAlly(", StringComparison.Ordinal),
			"Companions must delegate to shared allied shooting only after recruitment and life checks.");
		var survivorContract = Normalize(ReadSource("GameSurvivor.cs"));
		Require(
			contract: survivorContract,
			expected: "public override bool CanBeTargetedByEnemies => CanTakeDamage;",
			message: "Waiting and immortal companions must not become hostile targets."
		);
		Require(
			contract: survivorContract,
			expected: "AddCollisionTag(Controller.Body, PlayerCollisionTag)",
			message: "Companion physics shapes must share sentry and player friendly-fire exclusions."
		);
		Require(
			contract: survivorContract,
			expected: """
				GameAlliedCombat.FindTarget(
					ally: this,
					range: EquippedWeapon.Range,
					horizontalRange: true
				)
				""",
			message: "Shared companion targeting must preserve horizontal weapon range."
		);
		var alliedEnd = source.IndexOf("private static void Spawn(", alliedStart, StringComparison.Ordinal);
		var alliedSpawn = source[alliedStart..alliedEnd];
		Check(alliedSpawn.Contains("!Networking.IsHost", StringComparison.Ordinal)
			&& alliedSpawn.Contains("!shooter.IsValid()", StringComparison.Ordinal)
			&& alliedSpawn.Contains("!shooter.Active", StringComparison.Ordinal)
			&& alliedSpawn.Contains("shooter.Health <= 0f", StringComparison.Ordinal)
			&& !alliedSpawn.Contains("CanBeTargetedByEnemies", StringComparison.Ordinal)
			&& !alliedSpawn.Contains("CanTakeDamage", StringComparison.Ordinal),
			"Host allied shooting must require a living active shooter, not enemy targetability or mortality; immortal companions must still fire.");
		Require(
			contract: contract,
			expected: """
				projectile.IsEnemyProjectile = shooter is GameEnemy;
				""",
			message: "Projectile allegiance must remain captured at spawn."
		);
		Require(
			contract: contract,
			expected: """
				var clearance = projectile.CreateCollisionTrace()
					.Sphere(
						radius: radius,
						from: clearanceOrigin,
						to: collisionOrigin
					)
					.Run();
				""",
			message: "Muzzle clearance must use the same friendly exclusions as movement."
		);
		Require(
			contract: contract,
			expected: """
				var trace = CreateCollisionTrace().Sphere(
					radius: Radius,
					from: start,
					to: end
				).Run();
				""",
			message: "Each movement sweep, including pierced continuations, must apply friendly collision filters."
		);
		Require(
			contract: contract,
			expected: """
				var canDamage = target.IsValid() && target.CanTakeDamage && target.Health > 0f
					&& CanDamageTarget(target);
				""",
			message: "Passing through teammates must not grant friendly fire or change either projectile's damage targets."
		);
		Require(
			contract: contract,
			expected: """
				private bool CanDamageTarget(GameEntity target)
				{
					if (IsEnemyProjectile)
					{
						return target.CanBeTargetedByEnemies;
					}
					if (Shooter is not GamePlayer)
					{
						return target is GameEnemy;
					}
					return target is GameEnemy or GameSupplyCrate or GameDropship;
				}
				""",
			message: "Enemy shots may hit opted-in allies; autonomous allied shots hit only enemies, never teammates or reward crates."
		);
		Require(
			contract: contract,
			expected: """
				if (!canPierce)
				{
					Finish();
					return;
				}
				_remainingPierces--;
				start = trace.EndPosition;
				""",
			message: "Blocking hits must still finish non-piercing shots; friendly exclusions must not spend pierces."
		);
	}

	private static string ReadSource(string fileName = "GameWeaponProjectile.cs")
	{
		var path = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "ProjectileSources",
			path3: fileName
		);
		return File.ReadAllText(path);
	}

	private static string Normalize(string source)
	{
		var withoutComments = Regex.Replace(
			input: source,
			pattern: @"//[^\r\n]*",
			replacement: ""
		);
		return Regex.Replace(
			input: withoutComments,
			pattern: @"\s+",
			replacement: ""
		);
	}

	private static void Require(
		string contract,
		string expected,
		string message
	)
	{
		var expectedContract = Normalize(expected);
		var containsContract = contract.Contains(expectedContract, StringComparison.Ordinal);
		Check(containsContract, message);
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

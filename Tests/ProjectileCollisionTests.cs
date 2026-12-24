using System;
using System.IO;
using System.Text.RegularExpressions;

internal static class ProjectileCollisionTests
{
	// Source contracts cover trace setup without loading the engine's native physics runtime.
	internal static void Filters()
	{
		var source = ReadSource();
		var traceStart = source.IndexOf("private SceneTrace CreateCollisionTrace()", StringComparison.Ordinal);
		var traceEnd = source.IndexOf("private List<GameEnemy> FindSplashTargets(", StringComparison.Ordinal);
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
					foreach (var player in Scene.GetAllComponents<GamePlayer>())
					{
						trace = trace.IgnoreGameObjectHierarchy(player.GameObject);
					}
				}
				return trace;
			}
			""";
		var actualContract = Normalize(trace);
		var expectedContract = Normalize(expected);
		Check(actualContract == expectedContract,
			"Every trace must requery friendly hierarchies, including child colliders and new players, without health or pierce gating. "
			+ "World, enemy, crate and dropship collision must remain enabled for player shots; enemy shots must still collide with players. "
			+ "Only piercing shots may ignore enemy ragdolls and previously pierced targets.");
	}

	internal static void SharedSweeps()
	{
		var source = ReadSource();
		var contract = Normalize(source);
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
			message: "Each movement sweep, including pierced continuations, must rebuild friendly exclusions."
		);
		Require(
			contract: contract,
			expected: """
				var canDamage = target.IsValid() && target.CanTakeDamage && target.Health > 0f
					&& (IsEnemyProjectile ? target is GamePlayer : target is GameEnemy or GameSupplyCrate or GameDropship);
				""",
			message: "Passing through teammates must not grant friendly fire or change either projectile's damage targets."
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

	private static string ReadSource()
	{
		var path = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "ProjectileSources",
			path3: "GameWeaponProjectile.cs"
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

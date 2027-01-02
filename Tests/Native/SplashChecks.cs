if (!Game.IsPlaying || !Networking.IsHost || Game.ActiveScene?.Name != "game")
{
	throw new InvalidOperationException("Run only in the splash task's isolated playing game scene as host.");
}

var scene = Game.ActiveScene;
var manager = scene.GetAllComponents<GameManager>().Single();
if (manager.State != GameState.InProgress)
{
	throw new InvalidOperationException("A fresh active round is required.");
}

var player = scene.GetAllComponents<GamePlayer>().First(candidate => !candidate.IsProxy);
var report = typeof(GamePlayer).GetMethod(
	name: "ReportBulletHit",
	bindingAttr: System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
);
var spawners = scene.GetAllComponents<GameEnemySpawner>().Where(spawner => spawner.Enabled).ToArray();
var created = new List<GameObject>();
var passed = new List<string>();
var measurements = new List<object>();
var center = player.WorldPosition + Vector3.Forward * 200f;
foreach (var spawner in spawners)
{
	spawner.Enabled = false;
}

void Check(bool condition, string message)
{
	if (!condition)
	{
		throw new InvalidOperationException(message);
	}

	passed.Add(message);
}

GameEnemy Enemy(string name, Vector3 offset)
{
	GameObject root;
	using (scene.Push())
	{
		root = GameObject.Clone("prefabs/game_enemy.prefab");
	}

	created.Add(root);
	root.Name = name;
	root.WorldPosition = center + offset;
	var enemy = root.GetComponent<GameEnemy>();
	enemy.MaxHealth = 1000f;
	enemy.DescendOnSpawn = false;
	enemy.MoveSpeed = 0f;
	enemy.SeparationSpeed = 0f;
	enemy.PunchRange = 1f;
	enemy.ShowAttackHitboxes = false;
	if (!root.NetworkSpawn())
	{
		throw new InvalidOperationException("Native splash target must spawn on the host.");
	}

	return enemy;
}

void Hit(
	GameEnemy target,
	float damage,
	float fraction
)
{
	report.Invoke(
		obj: player,
		parameters: new object[] { target, Vector3.Forward, damage, damage * fraction, 0f, 1f, GameDamageType.Physical }
	);
}

try
{
	var direct = Enemy(name: "Splash direct", offset: Vector3.Zero);
	var near = Enemy(name: "Splash secondary", offset: Vector3.Left * 80f);
	var outside = Enemy(name: "Splash outside", offset: Vector3.Right * 121f);
	var chainOnly = Enemy(name: "Splash recursion sentinel", offset: Vector3.Left * 180f);
	await Task.Delay(millisecondsDelay: 250, cancellationToken: cancellationToken);
	Check(direct.CanTakeDamage && near.CanTakeDamage, "Real enemy prefabs finish host startup.");
	// Keep exact selection distances independent of gravity and enemy spacing during startup.
	direct.WorldPosition = center;
	near.WorldPosition = center + Vector3.Left * 80f;
	outside.WorldPosition = center + Vector3.Right * 121f;
	chainOnly.WorldPosition = center + Vector3.Left * 180f;
	var modifiers = GameShotModifiers.CaptureBullet(
		stacks: id => id == GameModifier.SplashChance ? 2 : 0,
		random: () => 1f
	);
	var directBefore = direct.Health;
	var nearBefore = near.Health;
	var outsideBefore = outside.Health;
	var chainBefore = chainOnly.Health;
	Hit(target: direct, damage: 80f, fraction: modifiers.SplashDamageMultiplier);
	Check(direct.Health == directBefore - 80f, "Direct damage stays 80, with no extra splash on the direct victim.");
	Check(near.Health == nearBefore - 20f, "Actual secondary health loss is 20: exactly 25% of the 80 source hit.");
	Check(outside.Health == outsideBefore, "Targets outside 120 units are excluded.");
	Check(chainOnly.Health == chainBefore, "Secondary hits cannot recursively splash nearby enemies.");
	var visual = scene.GetAllComponents<GameSplashVisual>().Single();
	var ring = visual.GetComponent<LineRenderer>();
	var light = visual.GetComponent<PointLight>();
	Check(ring.IsValid() && light.IsValid() && ring.VectorPoints.Count == 49
		&& (ring.VectorPoints[0] - visual.WorldPosition).Length > 0f,
		"One actual visible ring and light are dispatched by the accepted host impact.");
	Check(near.EffectStacks.Count == 0 && near.PlasmaCharges == 0,
		"Splash does not apply fire, shock, plasma or other secondary effects.");
	measurements.Add(new { Source = 80f, Secondary = nearBefore - near.Health, Fraction = modifiers.SplashDamageMultiplier });
	await Task.Delay(millisecondsDelay: 550, cancellationToken: cancellationToken);
	Check(!scene.GetAllComponents<GameSplashVisual>().Any(), "The transient effect expires without replay or lingering roots.");
	Check(near.Health == nearBefore - 20f, "One impact applies secondary damage exactly once, not again on updates.");

	near.Armor = 2;
	near.ExplosiveArmorCost = 5;
	var armorBefore = near.Health;
	Hit(target: direct, damage: 80f, fraction: modifiers.SplashDamageMultiplier);
	Check(near.Armor == 0 && MathF.Abs(near.Health - (armorBefore - 12f)) < 0.001f,
		"Existing explosive armor overflow is preserved: 20 raw splash becomes 12 health damage with 2/5 armor.");
	await Task.Delay(millisecondsDelay: 550, cancellationToken: cancellationToken);

	var wall = scene.CreateObject();
	created.Add(wall);
	wall.Name = "Splash LOS regression wall";
	wall.WorldPosition = center + Vector3.Left * 40f + Vector3.Up * 36f;
	var collider = wall.AddComponent<BoxCollider>();
	collider.Scale = new Vector3(
		x: 100f,
		y: 8f,
		z: 100f
	);
	await Task.Delay(millisecondsDelay: 100, cancellationToken: cancellationToken);
	direct.WorldPosition = center;
	near.WorldPosition = center + Vector3.Left * 80f;
	var blockedBefore = near.Health;
	Hit(target: direct, damage: 80f, fraction: modifiers.SplashDamageMultiplier);
	Check(near.Health == blockedBefore, "Native physics walls block secondary victim selection.");
	wall.Destroy();
	await Task.Delay(millisecondsDelay: 550, cancellationToken: cancellationToken);

	direct.WorldPosition = center;
	near.WorldPosition = center + Vector3.Left * 120f;
	var boundaryBefore = near.Health;
	Hit(target: direct, damage: 80f, fraction: modifiers.SplashDamageMultiplier);
	Check(near.Health == boundaryBefore - 20f, "A visible victim exactly at the 120-unit boundary is included.");
	await Task.Delay(millisecondsDelay: 550, cancellationToken: cancellationToken);

	direct.WorldPosition = center;
	near.WorldPosition = center + Vector3.Left * 80f;
	direct.TakeDamage(amount: direct.Health - 10f, bypassArmor: true);
	var lethalBefore = near.Health;
	Hit(target: direct, damage: 80f, fraction: modifiers.SplashDamageMultiplier);
	Check(direct.Health == 0f && near.Health == lethalBefore - 20f,
		"Lethal direct hits retain the pre-death splash victim snapshot.");
	Check(scene.GetAllComponents<GameSplashVisual>().Count() == 1,
		"Lethal direct hits still produce exactly one independent visible effect.");
	await Task.Delay(millisecondsDelay: 550, cancellationToken: cancellationToken);

	var solo = Enemy(name: "Splash solo impact", offset: Vector3.Forward * 500f);
	await Task.Delay(millisecondsDelay: 250, cancellationToken: cancellationToken);
	Hit(target: solo, damage: 80f, fraction: modifiers.SplashDamageMultiplier);
	Check(scene.GetAllComponents<GameSplashVisual>().Count() == 1,
		"Splash remains visible even when there are no secondary victims.");
	await Task.Delay(millisecondsDelay: 550, cancellationToken: cancellationToken);

	for (var pick = player.ModifierStacks(GameModifier.SplashChance); pick < 2; pick++)
	{
		player.AddExperience(amount: player.ExperienceToNextLevel);
		player.ModifierOptions.Clear();
		player.ModifierOptions.Add(GameModifier.SplashChance);
		player.SelectModifier(offerId: player.ModifierOfferId, modifier: GameModifier.SplashChance);
	}

	Check(player.ModifierStacks(GameModifier.SplashChance) == 2,
		"Real host upgrade selection grants guaranteed splash without changing the weapon.");
	var projectileTarget = Enemy(
		name: "Splash actual projectile direct",
		offset: Vector3.Right * 200f - Vector3.Forward * 200f
	);
	var projectileSecondary = Enemy(
		name: "Splash actual projectile secondary",
		offset: Vector3.Right * 200f - Vector3.Forward * 120f
	);
	await Task.Delay(millisecondsDelay: 250, cancellationToken: cancellationToken);
	var projectileDirectBefore = projectileTarget.Health;
	var projectileSecondaryBefore = projectileSecondary.Health;
	var weapon = new GameWeaponDefinition
	{
		Damage = 80f,
		ProjectileSpeed = 1000f,
		ProjectileRadius = 2f
	};
	GameWeaponProjectile.Spawn(
		shooter: player,
		weapon: weapon,
		position: player.WorldPosition,
		direction: Vector3.Right,
		range: 300f,
		convergeDistance: 0f
	);
	await Task.Delay(millisecondsDelay: 300, cancellationToken: cancellationToken);
	var actualDirect = projectileDirectBefore - projectileTarget.Health;
	var actualSecondary = projectileSecondaryBefore - projectileSecondary.Health;
	Check((actualDirect == 80f || actualDirect == 160f) && actualSecondary == actualDirect * 0.25f,
		"A real spawned projectile captures SPLASH and preserves the single critical roll: secondary is 25% of actual direct damage.");
	measurements.Add(new { ProjectileDirect = actualDirect, ProjectileSecondary = actualSecondary });
	await Task.Delay(millisecondsDelay: 550, cancellationToken: cancellationToken);
	Check(!scene.GetAllComponents<GameSplashVisual>().Any(),
		"Actual projectile impacts leave no stale visuals after expiration.");

	return new { Passed = passed, Measurements = measurements, RemoteClient = false, LateJoin = false };
}
finally
{
	foreach (var root in created)
	{
		if (root.IsValid())
		{
			root.Destroy();
		}
	}

	foreach (var spawner in spawners)
	{
		if (spawner.IsValid())
		{
			spawner.Enabled = true;
		}
	}
}

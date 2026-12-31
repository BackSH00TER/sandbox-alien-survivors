if (!Game.IsPlaying || !Networking.IsHost)
{
	throw new InvalidOperationException("Run only in an isolated, playing host runtime.");
}

var scene = Game.ActiveScene;
if (scene is null || Game.Ident != "local.alien_survivors" || scene.Name != "Trello86 Pickup Regression"
	|| scene.GetAllComponents<GameManager>().Any()
	|| scene.GetAllComponents<GamePlayer>().Any()
	|| scene.GetAllComponents<GameLootPickup>().Any())
{
	throw new InvalidOperationException("Wait for local.alien_survivors and an initialized empty scene named Trello86 Pickup Regression; never run against an existing round.");
}

var created = new List<GameObject>();
var passed = new List<string>();
var origin = new Vector3(
	x: 8192f,
	y: 8192f,
	z: 1024f
);
var contactMethod = typeof(GameLootPickup).GetMethod(
	name: "TryCollectTouching",
	bindingAttr: System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
) ?? throw new InvalidOperationException("The trigger-based collection method is missing.");

void Check(bool condition, string message)
{
	if (!condition)
	{
		throw new InvalidOperationException(message);
	}
}

async Task Settle()
{
	await Task.Delay(millisecondsDelay: 250, cancellationToken: cancellationToken);
}

GamePlayer CreatePlayer(Vector3 position)
{
	var obj = GameObject.Clone("prefabs/game_player.prefab");
	created.Add(obj);
	obj.WorldPosition = position;
	var player = obj.Components.Get<GamePlayer>();
	Check(player.IsValid(), "The real player prefab must contain GamePlayer.");
	player.ShowAttackDebug = false;
	player.ShowAttackHitboxes = false;
	return player;
}

GameLootPickup Spawn(LootKind kind, Vector3 position)
{
	var definition = GameLootCatalog.Get(kind);
	var pickup = GameLootPickup.Spawn(groundPosition: position, definition: definition);
	Check(pickup.IsValid(), $"Production spawning failed for {kind}.");
	created.Add(pickup.GameObject);
	return pickup;
}

try
{
	var floor = new GameObject(enabled: true, name: "Trello86 test floor");
	created.Add(floor);
	floor.WorldPosition = origin - Vector3.Up * 16f;
	var floorCollider = floor.AddComponent<BoxCollider>();
	floorCollider.Scale = new Vector3(
		x: 2048f,
		y: 2048f,
		z: 32f
	);
	floorCollider.Static = true;

	var first = CreatePlayer(origin);
	await Settle();
	var health = Spawn(LootKind.Health, first.WorldPosition);
	await Settle();
	var trigger = health.Components.Get<SphereCollider>();
	Check(trigger.IsValid() && trigger.IsTrigger, "Consumables must create a real sphere trigger.");
	var playerContacts = trigger.Touching.Count(collider => collider.Components.GetInAncestorsOrSelf<GamePlayer>() == first);
	Check(playerContacts >= 2, "Native contacts must include the real prefab's multiple child collider shapes.");
	Check(!health.Claimed && first.Health == first.MaxHealth, "Full health must retain the pickup.");
	var neighboringLoot = Spawn(LootKind.Health, first.WorldPosition + Vector3.Forward * 16f);
	var scenery = new GameObject(enabled: true, name: "Trello86 nonplayer contact probe");
	created.Add(scenery);
	scenery.WorldPosition = health.WorldPosition;
	var sceneryCollider = scenery.AddComponent<BoxCollider>();
	sceneryCollider.Scale = Vector3.One * 8f;
	sceneryCollider.Static = true;
	var enemy = new GameObject(enabled: true, name: "Trello86 enemy contact probe");
	created.Add(enemy);
	enemy.Tags.Add("alien_survivors_enemy");
	enemy.WorldPosition = health.WorldPosition;
	var enemyCollider = enemy.AddComponent<BoxCollider>();
	enemyCollider.Scale = Vector3.One * 8f;
	enemyCollider.Static = true;
	var custom = new GameObject(enabled: true, name: "Trello86 custom-tagged contact probe");
	created.Add(custom);
	custom.Tags.Add("trello86_unrelated");
	custom.WorldPosition = health.WorldPosition;
	var customCollider = custom.AddComponent<BoxCollider>();
	customCollider.Scale = Vector3.One * 8f;
	customCollider.IsTrigger = true;
	var ordinary = new GameObject(enabled: true, name: "Trello86 ordinary trigger probe");
	created.Add(ordinary);
	ordinary.WorldPosition = health.WorldPosition;
	var ordinaryTrigger = ordinary.AddComponent<SphereCollider>();
	ordinaryTrigger.Radius = 96f;
	ordinaryTrigger.IsTrigger = true;
	await Settle();
	var filteredContacts = trigger.Touching.ToArray();
	Check(filteredContacts.Length >= 2
		&& filteredContacts.All(collider => collider.Components.GetInAncestorsOrSelf<GamePlayer>() == first),
		"Physics contacts must exclude the floor, untagged scenery, enemies, custom-tagged triggers and neighboring loot.");
	Check(ordinaryTrigger.Touching.Contains(floorCollider)
		&& ordinaryTrigger.Touching.Any(collider => collider.Components.GetInAncestorsOrSelf<GamePlayer>() == first),
		"Ordinary triggers must retain contacts through the default collision rules.");
	Check(first.WorldPosition.z >= origin.z - 1f, "Ordinary solid collisions must still support the player on the floor.");
	neighboringLoot.GameObject.Destroy();
	scenery.Destroy();
	enemy.Destroy();
	custom.Destroy();
	ordinary.Destroy();
	await Settle();
	passed.Add("player-only contacts; ordinary trigger and solid defaults preserved");
	first.TakeDamage(amount: 20f, bypassArmor: true);
	await Settle();
	Check(!health.IsValid() && first.Health == first.MaxHealth, "Spawn-inside resting contacts must collect after injury without reentry.");
	passed.Add("spawn-inside, child/multiple shapes, full health -> injury");

	first.Armor = int.MaxValue;
	var armor = Spawn(LootKind.Armor, first.WorldPosition);
	await Settle();
	Check(armor.IsValid() && !armor.Claimed, "A full armor counter must not consume the pickup.");
	first.Armor = 0;
	await Settle();
	Check(!armor.IsValid() && first.Armor == 5, "Resting contacts must retry when counter capacity opens.");
	await Settle();
	Check(first.Armor == 5, "Multiple child colliders and subsequent steps must not duplicate a grant.");
	passed.Add("full counter -> capacity, exactly-once grant");

	var boundary = Spawn(LootKind.Health, first.WorldPosition + Vector3.Forward * 33f);
	await Settle();
	var boundaryTrigger = boundary.Components.Get<SphereCollider>();
	Check(boundaryTrigger.Touching.Any(collider => collider.Components.GetInAncestorsOrSelf<GamePlayer>() == first),
		"The 33-unit case must genuinely overlap a player collider.");
	first.TakeDamage(amount: 20f, bypassArmor: true);
	// Invoke before the next magnet step can move the pickup inside the radius.
	contactMethod.Invoke(obj: boundary, parameters: null);
	Check(boundary.IsValid() && !boundary.Claimed && first.Health < first.MaxHealth,
		"Collider extent must not enlarge the existing 32-unit center radius.");
	await Settle();
	Check(!boundary.IsValid() && first.Health == first.MaxHealth, "Magnet movement must eventually produce collectible contacts.");
	passed.Add("native overlap outside center radius; subsequent magnet collection");

	first.WorldPosition = origin - Vector3.Forward * 20f;
	var second = CreatePlayer(origin + Vector3.Forward * 20f);
	await Settle();
	first.Armor = int.MaxValue;
	second.Armor = 0;
	var contested = Spawn(LootKind.Armor, origin);
	await Settle();
	Check(!contested.IsValid() && first.Armor == int.MaxValue && second.Armor == 5,
		"An ineligible overlapping player must not starve an eligible player.");
	first.Armor = 0;
	second.Armor = 0;
	var shared = Spawn(LootKind.Armor, origin);
	await Settle();
	await Settle();
	Check(!shared.IsValid() && first.Armor + second.Armor == 5, "Two eligible overlapping players must receive one total grant.");
	second.GameObject.Destroy();
	first.WorldPosition = origin;
	passed.Add("ineligible + eligible overlap; two eligible players exactly once");

	first.Enabled = false;
	first.Armor = 0;
	var inactive = Spawn(LootKind.Armor, first.WorldPosition);
	await Settle();
	Check(inactive.IsValid() && !inactive.Claimed && first.Armor == 0, "Inactive player components must not collect.");
	first.Enabled = true;
	await Settle();
	Check(!inactive.IsValid() && first.Armor == 5, "Reactivated touching players must become eligible.");
	first.Armor = 0;
	first.TakeDamage(amount: 1000f, bypassArmor: true);
	await Settle();
	var dead = Spawn(LootKind.Armor, origin);
	await Settle();
	Check(first.IsDead && dead.IsValid() && !dead.Claimed, "Dead players must not collect.");
	first.ReviveInvulnerableSeconds = 0f;
	Check(first.ReviveAt(origin), "The dead test player must revive through the production path.");
	await Settle();
	Check(!dead.IsValid() && first.Armor == 5, "Revived players must collect after returning to contact.");
	first.RestoreHealth(first.MaxHealth);
	passed.Add("inactive -> active and dead -> revived eligibility");

	var blocked = Spawn(LootKind.Health, first.WorldPosition + Vector3.Forward * 24f);
	var wall = new GameObject(enabled: true, name: "Trello86 line-of-sight barrier");
	created.Add(wall);
	wall.WorldPosition = first.WorldPosition + Vector3.Forward * 12f + Vector3.Up * 26f;
	var wallCollider = wall.AddComponent<BoxCollider>();
	wallCollider.Scale = new Vector3(
		x: 2f,
		y: 80f,
		z: 8f
	);
	wallCollider.Static = true;
	first.TakeDamage(amount: 20f, bypassArmor: true);
	await Settle();
	Check(blocked.IsValid() && !blocked.Claimed, "A blocked line of sight must prevent attraction and collection.");
	wall.Destroy();
	await Settle();
	Check(!blocked.IsValid() && first.Health == first.MaxHealth, "Removing an obstruction must allow resting contacts to collect.");
	passed.Add("blocked line of sight -> obstruction removed");

	var disabled = Spawn(LootKind.Health, first.WorldPosition);
	await Settle();
	var disabledTrigger = disabled.Components.Get<SphereCollider>();
	disabled.Enabled = false;
	Check(!disabledTrigger.Enabled, "Disabling the pickup component must disable its trigger.");
	disabled.Enabled = true;
	await Settle();
	Check(disabledTrigger.Enabled, "Reenabling the pickup must restore its trigger.");
	disabled.Destroy();
	await Settle();
	Check(!disabledTrigger.IsValid(), "Destroying only the component must remove its trigger.");
	passed.Add("component disable, reenable and destruction cleanup");

	var expired = Spawn(LootKind.Armor, origin + Vector3.Left * 500f);
	expired.LifetimeSeconds = 0.1f;
	var expiredObject = expired.GameObject;
	await Settle();
	Check(!expiredObject.IsValid(), "Unclaimed pickups must still expire.");
	var weapon = Spawn(LootKind.Rifle, first.WorldPosition);
	await Settle();
	Check(weapon.IsValid() && !weapon.Claimed && !weapon.Components.Get<SphereCollider>().IsValid(),
		"Weapons must remain interaction-only without an automatic collection trigger.");
	passed.Add("expiry cleanup and interaction-only weapons");

	return new { Passed = passed.ToArray(), Limitations = "Host-native physics only. No remote-client transport, host migration or round pause/resume coverage." };
}
finally
{
	foreach (var obj in created)
	{
		if (obj.IsValid())
		{
			obj.Destroy();
		}
	}
}

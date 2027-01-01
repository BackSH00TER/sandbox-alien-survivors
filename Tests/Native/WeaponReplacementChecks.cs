if (!Game.IsPlaying || !Networking.IsHost)
{
	throw new InvalidOperationException("Run only in an isolated, playing host runtime.");
}

var scene = Game.ActiveScene;
if (scene?.Name != "Trello166 Weapon Replacement" || scene.GetAllComponents<GameManager>().Any()
	|| scene.GetAllComponents<GamePlayer>().Any() || scene.GetAllComponents<GameLootPickup>().Any())
{
	throw new InvalidOperationException("Use an empty scene named Trello166 Weapon Replacement, never an existing round.");
}

var created = new List<GameObject>();
var passed = new List<string>();
var origin = new Vector3(
	x: 8192f,
	y: 8192f,
	z: 1024f
);
var equipMethod = typeof(GameLootPickup).GetMethod(
	name: "TryEquip",
	bindingAttr: System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
) ?? throw new InvalidOperationException("Production weapon pickup method is missing.");

void Check(bool condition, string message)
{
	if (!condition)
	{
		throw new InvalidOperationException(message);
	}
}

bool Equip(GameLootPickup pickup, GamePlayer player)
{
	var result = equipMethod.Invoke(obj: pickup, parameters: new object[] { player });
	return result is true;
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

GameLootPickup[] Pickups()
{
	return scene.GetAllComponents<GameLootPickup>().Where(x => x.Active && !x.Claimed).ToArray();
}

try
{
	var floor = new GameObject(enabled: true, name: "Trello166 test floor");
	created.Add(floor);
	floor.WorldPosition = origin - Vector3.Up * 16f;
	var collider = floor.AddComponent<BoxCollider>();
	collider.Scale = new Vector3(
		x: 2048f,
		y: 2048f,
		z: 32f
	);
	collider.Static = true;
	var first = CreatePlayer(origin);
	var second = CreatePlayer(origin + Vector3.Left * 32f);
	await Settle();
	var pistol = ResourceLibrary.Get<GameWeaponDefinition>("weapons/pistol.weapon");
	// Editor play restarts can restore equipment from the existing player records.
	Check(first.EquipWeapon(pistol) && second.EquipWeapon(pistol), "The test must establish the real starting pistol through production equip.");

	var rifle = Spawn(LootKind.Rifle, origin + Vector3.Forward * 24f);
	await Settle();
	Check(Equip(rifle, first), "The first weapon replacement must succeed.");
	Check(first.EquippedWeapon.ResourcePath == "weapons/rifle.weapon", "The new rifle must be equipped.");
	var drops = Pickups();
	Check(drops.Length == 1 && drops[0].Weapon == pistol, "Replacing the starting pistol must leave exactly one pickup of that same resource.");
	var droppedPistol = drops[0];
	Check(droppedPistol.Dropper == first, "The drop must remember the replacing player.");
	Check(MathF.Abs(droppedPistol.WorldPosition.z - (origin.z + 16f)) < 1f, "The drop must rest at the grounded pickup height.");
	Check(!Equip(droppedPistol, first) && first.EquippedWeapon.ResourcePath == "weapons/rifle.weapon", "Immediate self-repickup must be rejected.");
	Check(GameLootPickup.FindNearestWeapon(first) == null, "The blocked self-drop must not show a pickup prompt.");
	Check(!Equip(rifle, second) && Pickups().Length == 1, "A second claim of the original pickup must not duplicate the drop.");
	passed.Add("starting pistol -> rifle, exact resource, grounded drop, self-block and replay rejection");

	Check(second.EquipWeapon(ResourceLibrary.Get<GameWeaponDefinition>("weapons/bat.weapon")), "The teammate must equip a distinct weapon.");
	Check(Equip(droppedPistol, second), "A teammate must be able to collect the dropped pistol immediately.");
	Check(second.EquippedWeapon == pistol, "The teammate must receive the original weapon identity.");
	drops = Pickups();
	Check(drops.Length == 1 && drops[0].Weapon.ResourcePath == "weapons/bat.weapon", "Teammate collection must replace their weapon with one real bat drop.");
	Check(!Equip(droppedPistol, first) && Pickups().Length == 1, "Competing host claims must grant the pistol and create its replacement once.");
	passed.Add("teammate pickup, chained replacement, competing claims exactly once");

	var batDrop = drops[0];
	Check(!Equip(batDrop, second), "The teammate must not immediately swap back.");
	second.WorldPosition = origin + Vector3.Left * 250f;
	await Settle();
	Check(batDrop.Dropper == null, "Leaving interaction range must release self-protection.");
	second.WorldPosition = origin + Vector3.Left * 32f;
	await Settle();
	Check(Equip(batDrop, second), "Returning later must allow a deliberate swap.");
	passed.Add("leave-and-return clears self-protection without a swap loop");

	foreach (var pickup in Pickups())
	{
		pickup.GameObject.Destroy();
	}
	var same = Spawn(LootKind.Rifle, first.WorldPosition);
	await Settle();
	Check(!Equip(same, first) && !same.Claimed && Pickups().Length == 1, "A duplicate same-weapon pickup must remain unclaimed with no replacement drop.");
	Check(GameLootPickup.FindNearestWeapon(first) == null, "Duplicate weapons must not obscure usable weapon prompts.");
	Check(!first.EquipWeapon(null) && first.EquippedWeapon.ResourcePath == "weapons/rifle.weapon", "A failed equip must preserve the equipped weapon.");
	second.WorldPosition = origin + Vector3.Left * 500f;
	Check(!Equip(same, second) && !same.Claimed && Pickups().Length == 1, "Out-of-range pickup must leave loot and equipment unchanged.");
	same.GameObject.Destroy();
	await Settle();
	var rejected = Spawn(LootKind.Shotgun, first.WorldPosition);
	await Settle();
	first.Enabled = false;
	Check(!Equip(rejected, first) && !rejected.Claimed && Pickups().Length == 1, "Inactive players must not collect a different weapon.");
	first.Enabled = true;
	var pickupWeaponProperty = typeof(GameLootPickup).GetProperty(nameof(GameLootPickup.Weapon));
	pickupWeaponProperty.SetValue(obj: rejected, value: null);
	Check(!Equip(rejected, first) && !rejected.Claimed && Pickups().Length == 1, "A missing pickup weapon must not consume loot or create a replacement.");
	rejected.GameObject.Destroy();
	passed.Add("same-weapon, missing equip/loot weapon, out-of-range and inactive failures retain loot");

	var unarmedPlayer = CreatePlayer(origin);
	await Settle();
	var equippedProperty = typeof(GamePlayer).GetProperty(nameof(GamePlayer.EquippedWeapon));
	equippedProperty.SetValue(obj: unarmedPlayer, value: null);
	var shotgun = Spawn(LootKind.Shotgun, origin + Vector3.Forward * 24f);
	Check(unarmedPlayer.EquippedWeapon == null, "The player must genuinely be unarmed.");
	Check(Equip(shotgun, unarmedPlayer) && Pickups().Length == 0, "First equip without a previous weapon must create no drop.");
	unarmedPlayer.GameObject.Destroy();
	passed.Add("unarmed first equip has no phantom drop");

	var expiry = Spawn(LootKind.BaseballBat, origin + Vector3.Left * 500f);
	expiry.LifetimeSeconds = 0.1f;
	await Settle();
	Check(!expiry.IsValid(), "Weapon pickups must retain normal expiry.");
	passed.Add("weapon expiry");
	return new { Passed = passed.ToArray(), Limitations = "Host-native runtime with two local player prefabs, not remote multiplayer transport, late join or host migration." };
}
finally
{
	foreach (var pickup in Pickups())
	{
		pickup.GameObject.Destroy();
	}
	foreach (var obj in created)
	{
		if (obj.IsValid())
		{
			obj.Destroy();
		}
	}
}

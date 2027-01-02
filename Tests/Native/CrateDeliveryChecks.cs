if (!Game.IsPlaying || !Networking.IsHost)
{
	throw new InvalidOperationException("Run only in an isolated, playing host runtime.");
}

var scene = Game.ActiveScene;
if (scene?.Name != "Trello174 Crate Delivery" || scene.GetAllComponents<GameSupplyCrate>().Any()
	|| scene.GetAllComponents<GameManager>().Any())
{
	throw new InvalidOperationException("Use an empty scene named Trello174 Crate Delivery, never an existing round.");
}

var created = new List<GameObject>();
var passed = new List<string>();
var origin = new Vector3(
	x: 0f,
	y: 0f,
	z: 1024f
);
var privateFields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var fallingField = typeof(GameSupplyCrate).GetField("_fallingSound", privateFields);
var landingField = typeof(GameSupplyCrate).GetField("_landingSound", privateFields);

void Check(bool condition, string message)
{
	if (!condition)
	{
		throw new InvalidOperationException(message);
	}
}

GameSupplyCrate Spawn(Vector3 position, float height = 180f)
{
	var crate = GameSupplyCrate.Spawn(
		groundPosition: position,
		rifle: null,
		shotgun: null,
		deliveryHeight: height
	);
	Check(crate.IsValid(), "Production crate spawn failed.");
	created.Add(crate.GameObject);
	return crate;
}

async Task Settle(int milliseconds = 150)
{
	await Task.Delay(millisecondsDelay: milliseconds, cancellationToken: cancellationToken);
}

try
{
	var floor = new GameObject(enabled: true, name: "Delivery test floor");
	created.Add(floor);
	floor.WorldPosition = origin - Vector3.Up * 16f;
	var floorCollider = floor.AddComponent<BoxCollider>();
	floorCollider.Scale = new Vector3(
		x: 2048f,
		y: 2048f,
		z: 32f
	);
	floorCollider.Static = true;
	await Settle();

	var crate = Spawn(origin, height: 300f);
	await Settle();
	var renderer = crate.GetComponentsInChildren<ModelRenderer>().Single(model => model.GameObject.Name == "Crate Visual");
	Check(renderer.Model.ResourcePath == "models/loot/mod_crate_supply.vmdl", "The authored supply model must be preserved.");
	Check(!crate.IsLanded && !crate.CanTakeDamage && !crate.GetComponent<BoxCollider>(includeDisabled: true).Enabled, "An airborne crate must not be damaged or obstruct gameplay.");
	var visualPosition = renderer.WorldPosition;
	Check(visualPosition.z > crate.WorldPosition.z + 100f, "The real crate renderer must start above its reserved ground root.");
	Check(crate.GameObject.Children.Any(child => child.Children.Any(part => part.Name == "Crate Parachute")), "A real rendered parachute must accompany the real crate.");
	var health = crate.Health;
	crate.TakeDamage(amount: 100f);
	Check(crate.IsValid() && crate.Health == health && !scene.GetAllComponents<GameLootPickup>().Any(), "Midair damage must not break the crate or release loot.");
	passed.Add("real authored crate descends; canopy present; airborne collision/damage/loot gated");

	var falling = fallingField.GetValue(crate) as SoundHandle;
	Check(falling != null && falling.IsPlaying, "A real falling sound handle must be playing.");
	await Settle(milliseconds: 400);
	Check(renderer.WorldPosition.z < visualPosition.z && renderer.WorldPosition.z >= crate.WorldPosition.z, "The rendered crate must actually descend without crossing the ground.");
	var sustainedFalling = fallingField.GetValue(crate) as SoundHandle;
	var sameFallingHandle = ReferenceEquals(falling, sustainedFalling);
	Check(sameFallingHandle && falling.IsPlaying, "The subtle falling sound must sustain rather than restart every short whoosh.");
	var landingDeadline = RealTime.Now + 6f;
	while (!crate.IsLanded)
	{
		Check(RealTime.Now < landingDeadline, "The host must finish delivery within its expected flight duration.");
		var currentFalling = fallingField.GetValue(crate) as SoundHandle;
		var stillSameFalling = ReferenceEquals(falling, currentFalling);
		Check(stillSameFalling, "Normal delivery must keep one sustained falling handle for the complete descent.");
		await Settle(milliseconds: 20);
	}
	Check(crate.IsLanded && crate.CanTakeDamage && crate.GetComponent<BoxCollider>().Enabled, "The host must enable damage/collision on landing.");
	Check(renderer.WorldPosition == crate.WorldPosition, "Landing must stop exactly at the approved resting position.");
	Check(!crate.GetComponentsInChildren<ModelRenderer>().Any(model => model.GameObject.Name == "Crate Parachute"), "Landing must remove the canopy.");
	Check((fallingField.GetValue(crate) as SoundHandle)?.IsPlaying != true, "Landing must stop the falling sound.");
	var landingSound = landingField.GetValue(crate) as SoundHandle;
	Check(landingSound?.IsPlaying == true, "The host-confirmed landing must play a real thud.");
	await Settle(milliseconds: 250);
	Check(ReferenceEquals(landingSound, landingField.GetValue(crate)), "Subsequent grounded updates cannot replay the thud.");
	passed.Add("host landing enables crate; canopy and falling sound stop; no duplicate thud");

	crate.TakeDamage(amount: 100f);
	await Settle();
	Check(!crate.IsValid(), "The landed crate must break through normal damage.");
	var pickups = scene.GetAllComponents<GameLootPickup>().ToArray();
	Check(pickups.Length >= 1 && pickups.Length <= 3, "Normal landed damage must release the existing one-to-three loot items.");
	foreach (var pickup in pickups)
	{
		created.Add(pickup.GameObject);
	}
	foreach (var orb in scene.GetAllComponents<GameExperienceOrb>())
	{
		created.Add(orb.GameObject);
	}
	passed.Add("landed crate retains ordinary damage and loot path");

	var roof = new GameObject(enabled: true, name: "Delivery test roof");
	created.Add(roof);
	roof.WorldPosition = origin + Vector3.Left * 300f + Vector3.Up * 180f;
	var roofCollider = roof.AddComponent<BoxCollider>();
	roofCollider.Scale = new Vector3(
		x: 200f,
		y: 200f,
		z: 16f
	);
	roofCollider.Static = true;
	await Settle();
	var underRoof = Spawn(origin + Vector3.Left * 300f, height: 300f);
	var roofRenderer = underRoof.GetComponentsInChildren<ModelRenderer>().First(model => model.GameObject.Name == "Crate Visual");
	Check(roofRenderer.WorldPosition.z + 89f < roof.WorldPosition.z - 8f, "The complete canopy envelope must stay below the roof.");
	await Settle(milliseconds: 1100);
	Check(underRoof.IsLanded, "A shortened under-roof delivery must reach its original ground point.");
	passed.Add("static roof clearance shortens descent without falling through roof");

	var cancelled = Spawn(origin + Vector3.Right * 300f);
	await Settle();
	var cancelledSound = fallingField.GetValue(cancelled) as SoundHandle;
	cancelled.Enabled = false;
	await Settle();
	Check(cancelledSound?.IsPlaying != true && !cancelled.GetComponentsInChildren<ModelRenderer>().Any(), "Disabling must remove local geometry and stop the falling sound.");
	cancelled.Enabled = true;
	await Settle();
	Check(cancelled.GetComponentsInChildren<ModelRenderer>().Any(), "Re-enabling must rebuild current delivery geometry.");
	cancelled.GameObject.Destroy();
	await Settle();
	Check((fallingField.GetValue(cancelled) as SoundHandle)?.IsPlaying != true, "Deletion must stop delivery audio.");
	passed.Add("disable/re-enable/deletion cleanup");

	var rifle = ResourceLibrary.Get<GameWeaponDefinition>("weapons/rifle.weapon");
	var shotgun = ResourceLibrary.Get<GameWeaponDefinition>("weapons/shotgun.weapon");
	var airdrop = GameWeaponAirdrop.Spawn(
		groundPosition: origin + Vector3.Forward * 500f,
		rifle: rifle,
		shotgun: shotgun
	);
	Check(airdrop.IsValid(), "The real weapon aircraft must spawn.");
	created.Add(airdrop.GameObject);
	await Settle(milliseconds: 3200);
	var weaponCrates = scene.GetAllComponents<GameSupplyCrate>().Where(item => item.Kind == GameCrateKind.Weapon).ToArray();
	Check(weaponCrates.Length == 1 && !weaponCrates[0].IsLanded, "The aircraft must release exactly one real descending weapon crate at three seconds.");
	var weaponCrate = weaponCrates[0];
	created.Add(weaponCrate.GameObject);
	var weaponModel = weaponCrate.GetComponentsInChildren<ModelRenderer>().Single(model => model.GameObject.Name == "Crate Visual");
	Check(weaponModel.Model.ResourcePath == "models/loot/mod_crate_weapon.vmdl", "The aircraft must release the approved weapon model, not a box stand-in.");
	await Settle(milliseconds: 2200);
	Check(weaponCrate.IsLanded && weaponCrate.CanTakeDamage, "The aircraft's real crate must become ready at landing.");
	weaponCrate.TakeDamage(amount: 100f);
	await Settle(milliseconds: 1200);
	Check(!airdrop.IsValid() && !scene.GetAllComponents<GameSupplyCrate>().Any(item => item.Kind == GameCrateKind.Weapon), "Departure or destroying the landed cargo cannot spawn another crate.");
	foreach (var pickup in scene.GetAllComponents<GameLootPickup>())
	{
		created.Add(pickup.GameObject);
	}
	foreach (var orb in scene.GetAllComponents<GameExperienceOrb>())
	{
		created.Add(orb.GameObject);
	}
	passed.Add("aircraft releases exactly one approved weapon crate; landing/destruction/departure do not duplicate cargo");

	var grounded = Spawn(origin + Vector3.Forward * 300f, height: 0f);
	await Settle();
	Check(grounded.IsLanded && grounded.CanTakeDamage && fallingField.GetValue(grounded) == null, "Already-grounded delivery must not replay falling or landing sounds.");
	var ending = Spawn(origin + Vector3.Backward * 300f);
	await Settle();
	var managerObject = new GameObject(enabled: true, name: "Delivery test round");
	created.Add(managerObject);
	var roundObject = new GameObject(
		parent: managerObject,
		enabled: true,
		name: "Round State"
	);
	var round = roundObject.AddComponent<GameRoundState>();
	var manager = managerObject.AddComponent<GameManager>();
	round.State = GameState.Ended;
	await Settle();
	Check(!ending.IsValid() && !grounded.IsValid() && !underRoof.IsValid(), "Round end must remove both airborne and landed crates.");
	managerObject.Destroy();
	await Settle();
	var restarted = Spawn(origin);
	await Settle();
	Check(!restarted.IsLanded && !restarted.CanTakeDamage, "A fresh round delivery must not inherit a previous landing.");
	passed.Add("already-grounded audio suppression; real round-end removal; fresh delivery reset");
	return new { Passed = passed };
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

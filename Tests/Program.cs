using System;
using System.Collections.Generic;
using System.Linq;

var tests = new (string Name, Action Run)[]
{
	("extraction checklist tracks current and reset phase snapshots", ExtractionTests.Checklist),
	("extraction scales living rescues and reopens rescue without losing relay work", ExtractionTests.Population),
	("extraction pickup visuals stay hidden until called across reset snapshots", ExtractionTests.PickupVisibility),
	("extraction rescue sites enforce each travel and separation boundary", ExtractionTests.SiteSeparation),
	("extraction checklist retains completed work across departure and failure", ExtractionTests.ChecklistDeparture),
	("extraction relay holds progress without suppressing combat", ExtractionTests.Relay),
	("extraction boarding requires physical ground-level zone presence", ExtractionTests.Zone),
	("extraction departure distinguishes complete partial and failed", ExtractionTests.Results),
	("extraction inbound swarm ramps without changing survival", ExtractionTests.Swarm),
	("extraction omits survival match boss from its schedule", ExtractionTests.Schedule),
	("daynight cycle wraps shared elapsed time and supports accelerated duration", DayNightCycleTests.Wrap),
	("daynight cycle interpolates smoothly through dusk night dawn and wrap", DayNightCycleTests.Transitions),
	("daynight cycle rejects invalid clock and tuning inputs", DayNightCycleTests.Invalid),
	("daynight cycle scene and shared round lifecycle wiring", DayNightCycleTests.LifecycleWiring),
	("force field acquisition uses real rare choices and caps", ForceFieldTests.Acquisition),
	("force field consumes hits, depletes and recharges at exact boundaries", ForceFieldTests.HitsAndRecharge),
	("force field invalid tuning is rejected", ForceFieldTests.InvalidTuning),
	("sentry placement rejects remote, nonfinite and unsupported ground", SentryTests.Placement),
	("sentry remaining life reflects synchronized age, duration, expiry and invalid state", SentryTests.RemainingLife),
	("sentry lifetime HUD preserves health and replicated lifecycle visibility", SentryTests.LifetimeHud),
	("sentry authority accepts remote owners and guards replay, expiry and cleanup", SentryTests.AuthorityAndLifecycle),
	("sentry debug grants retain host authority, carry limits and menu refresh", SentryTests.DebugGrant),
	("stat submission survives rejoin, stale snapshots and serialization", StatSubmissionTests.Rejoin),
	("stat submission sends only new kill and completion progress", StatSubmissionTests.Deltas),
	("stat submission rejects invalid host totals", StatSubmissionTests.Invalid),
	("stat submission upgrades revival and single-run level checkpoints without replay", StatSubmissionTests.RevivalsAndLevels),
	("stat submission rejects invalid revival totals and levels", StatSubmissionTests.InvalidProgress),
	("stat submission credits each boss victory participant but only one global session", StatSubmissionTests.BossVictories),
	("stat submission upgrades global boss checkpoints without replay", StatSubmissionTests.GlobalBossReplay),
	("teammate indicators hide for onscreen targets", TeammateIndicatorTests.OnScreen),
	("teammate indicators and objective arrows handle projections clamped to the edge", TeammateIndicatorTests.ClampedProjection),
	("teammate indicators clamp cardinal edges and arrows", TeammateIndicatorTests.Edges),
	("teammate indicators preserve direction across aspect ratios", TeammateIndicatorTests.AspectRatios),
	("teammate indicators handle behind-camera and camera-plane targets", TeammateIndicatorTests.BehindCamera),
	("teammate indicators handle invalid viewports and resizing", TeammateIndicatorTests.InvalidAndResize),
	("teammate indicators share edge layout with existing objectives", TeammateIndicatorTests.SharedObjectiveEdges),
	("catalog coverage and prerequisites", Catalog),
	("offers are eligible and distinct", Offers),
	("extra options scale, cap and respect eligibility", ExtraOptions),
	("modifier metadata and stable IDs are complete", ModifierCatalogTests.Coverage),
	("modifier categories match their upgrades", ModifierCatalogTests.Categories),
	("modifier rarity-first draws preserve exact probabilities", ModifierCatalogTests.Rarities),
	("empty modifier buckets renormalize, including rerolls", ModifierCatalogTests.EmptyBuckets),
	("modifier effects apply through the catalog", ModifierCatalogTests.Effects),
	("every upgrade card shows a stat change", ModifierStatPreviewTests.EveryUpgradeShowsAChange),
	("upgrade card numbers match gameplay", ModifierStatPreviewTests.ValuesMatchGameplay),
	("new modifier progression, caps and prerequisites", ShotModifierTests.Progression),
	("bullet procs capture independent immutable settings", ShotModifierTests.Bullets),
	("bonus bullets widen the fan up to a limit", ShotModifierTests.BulletFan),
	("bonus volleys roll once per trigger and cap their chance", ShotModifierTests.Volleys),
	("cursor aim finds the bullet plane", PlayerAimTests.Points),
	("shots from an offset muzzle pass through the cursor", PlayerAimTests.Convergence),
	("aiming at or inside the muzzle stays stable", PlayerAimTests.CloseRange),
	("the right stick aims in screen directions", PlayerAimTests.Stick),
	("the right stick turns the aim at a limited speed", PlayerAimTests.StickSpeed),
	("the right stick feels the same at any frame rate", PlayerAimTests.StickFrameRate),
	("aim assist fades in and never traps the aim", PlayerAimTests.Assist),
	("controller card cycling wraps around", ControllerNavigationTests.Cycle),
	("controller menus move to the nearest row and button", ControllerNavigationTests.Directions),
	("controller menus stop at the edges", ControllerNavigationTests.Edges),
	("held directions step once, wait, then repeat", ControllerNavigationTests.Repeat),
	("controller buttons do not clash", ControllerNavigationTests.Bindings),
	("visible shots meet their collision path at the cursor", PlayerAimTests.VisualHeights),
	("grenade catalog covers every kind with its own throw action", GrenadeTests.Catalog),
	("grenade throws land on their target within range", GrenadeTests.Throws),
	("frag bounces lose speed and come to rest", GrenadeTests.Bounces),
	("grenade pickups stop at the carry limit", GrenadeTests.Pickups),
	("weapon recoil snaps back and recovers", WeaponRecoilTests.Cycle),
	("rapid fire keeps recoil smooth and bounded", WeaponRecoilTests.RapidFire),
	("melee swings reach the closest edge of their arc", MeleeWeaponTests.Arc),
	("bonus bullets widen melee swings up to a full circle", MeleeWeaponTests.BonusBullets),
	("melee swings hit level on the aim and return to the stance", MeleeWeaponTests.Swing),
	("interrupted melee swings continue smoothly", MeleeWeaponTests.InterruptedSwing),
	("projectile collision filters exclude player tags without scanning players", ProjectileCollisionTests.Filters),
	("projectile player tags cover controller physics shapes at startup", ProjectileCollisionTests.PlayerCollisionTags),
	("projectile muzzle clearance and travel share collision and damage rules", ProjectileCollisionTests.SharedSweeps),
	("blood splatter shrinks and stops at its scene limits", BloodSplatterTests.Limits),
	("blood splats spread, hold and fade out", BloodSplatterTests.DecalLifetime),
	("blood splat shapes are stable, distinct and uncropped", BloodSplatterTests.Shapes),
	("power shots guarantee double damage and shorten their interval", ShotModifierTests.PowerShots),
	("invalid shot rolls are rejected", ShotModifierTests.Invalid),
	("critical chance progression and bullet damage are captured once", ShotModifierTests.CriticalHits),
	("critical effects preserve fire ticks, spread and shock chains", ShotModifierTests.CriticalEffects),
	("loot catalog is rebuilt when code reloads", LootCatalogTests.RebuiltOnReload),
	("pickup text shows what was really gained", LootCatalogTests.PopupTexts),
	("pickup bonuses use scaled amounts and armor capacity", LootCatalogTests.Bonuses),
	("health pickups also heal survivors when the player is full", LootCatalogTests.SharedHealth),
	("invalid modifier draws and IDs are rejected", ModifierCatalogTests.Invalid),
	("vacuum range scales, caps and uses common rarity", Vacuum),
	("rerolls change the set without unlocking unavailable modifiers", Rerolls),
	("expanded rerolls preserve size and eligible alternatives", ExpandedRerolls),
	("reroll stat appears once in the upgrades scorecard", RerollStat),
	("weighted draw boundaries", Weights),
	("shared rarity presentation and independent tuning", RarityDrawTests.Presentation),
	("shared rarity draws preserve probabilities and random consumption", RarityDrawTests.Draws),
	("shared rarity draws reject invalid inputs and empty selected buckets", RarityDrawTests.Invalid),
	("loot catalog coverage, effects and magnet flags", LootCatalogTests.Coverage),
	("loot callbacks apply effects and enforce eligibility", LootCatalogTests.Collection),
	("loot rarity buckets preserve exact probabilities", LootCatalogTests.Drops),
	("weapon crates drop only weapons with valid boundaries", LootCatalogTests.WeaponDrops),
	("crate coverage reaches the new map edges and scales density", CrateSpawnCoverageTests.MapCoverage),
	("crate coverage accepts only navigation-resolved reachable cells", CrateSpawnCoverageTests.BlockedPassages),
	("crate coverage retains navigation-resolved ground heights", CrateSpawnCoverageTests.GroundHeights),
	("crate coverage bounds per-frame work and total density", CrateSpawnCoverageTests.BoundedWorkAndDensity),
	("crate coverage distributes initial and replacement cell passes", CrateSpawnCoverageTests.DistributedCells),
	("crate coverage uses shared navigation and requires complete paths", CrateSpawnCoverageTests.NavigationContract),
	("crate delivery descends steadily and clamps at ground", CrateSpawnCoverageTests.Descent),
	("crate delivery retains shortened roof clearance and remote clock offsets", CrateSpawnCoverageTests.ShortDelivery),
	("crate delivery rejects nonfinite timing and invalid speeds", CrateSpawnCoverageTests.InvalidDelivery),
	("loot catalog preserves prototype visuals", LootCatalogTests.Visuals),
	("invalid loot rolls and kinds are rejected", LootCatalogTests.Invalid),
	("repeated sounds are limited per sound", SoundTests.Throttle),
	("repeated sounds are limited per source", SoundTests.ThrottleSources),
	("sound trigger authority and cleanup contracts", SoundTests.CoverageContracts),
	("sound resources contain distinct spatial waveforms", SoundTests.SourceResources),
	("enemy aggro switches only after the cooldown", EnemyAggroTests.Cooldown),
	("enemy aggro handles unavailable targets", EnemyAggroTests.Unavailable),
	("boss marker prefers the current scheduled boss", BossMarkerTests.CurrentBoss),
	("boss marker fallback selection is deterministic", BossMarkerTests.DeterministicFallback),
	("boss marker clears through spawn death removal and round end", BossMarkerTests.Lifecycle),
	("boss marker excludes invalid health and positions", BossMarkerTests.InvalidTargets),
	("objective marker points to visible targets without top-edge clipping", ObjectiveMarkerTests.Onscreen),
	("objective marker edge placement and angles respect viewport aspect", ObjectiveMarkerTests.EdgesAndAspect),
	("objective marker handles behind-camera and camera-plane directions", ObjectiveMarkerTests.BehindAndCameraPlane),
	("objective marker survives viewport initialization and resize", ObjectiveMarkerTests.ViewportLifecycle),
	("objective marker shares edge math without changing caller-specific layouts", ObjectiveMarkerTests.SharedEdgeLayouts),
	("target healthbars select only bosses and marked minibosses", TargetHealthbarTests.Enemies),
	("target healthbars preserve current/max health and hide dead targets", TargetHealthbarTests.Health),
	("target healthbars hide offscreen and behind-camera anchors", TargetHealthbarTests.Visibility),
	("target healthbars keep replicated lifecycle and damageable-only HUD wiring", TargetHealthbarTests.Wiring),
	("enemy aggro expires without new hits", EnemyAggroTests.Expiry),
	("enemies avoid swarmed players", EnemyAggroTests.CrowdedTarget),
	("ranged enemies strafe away from crowded sides", RangedEnemySpacingTests.Spreading),
	("ranged enemies strafe randomly when evenly spread", RangedEnemySpacingTests.Balanced),
	("enemy flail arms swing overhead without crossing the body", EnemyFlailTests.ArmMotion),
	("enemy flail eases out before landing", EnemyFlailTests.LandingBlend),
	("enemy flail arms move independently within limits", EnemyFlailTests.ArmsAreIndependent),
	("each lobby slot has its own pose", LobbyPoseTests.UniquePerSlot),
	("lobby pose arms stay outside the body", LobbyPoseTests.UpperArmsStayOutsideBody),
	("player body follows aim with bounded torso twist", PlayerBodyFacing),
	("upper-body aim aligns the animated weapon with facing", HeldWeaponAiming),
	("enemy prefabs contain one typed enemy and preserve their tuning", EnemyPrefabTests.Variants),
	("gameplay spawner references all four enemy prefabs", EnemyPrefabTests.SpawnerReferences),
	("player prefabs use directional locomotion", EnemyPrefabTests.PlayerLocomotion),
	("player model faces its aim and preserves movement directions", PlayerModelFacing),
	("player movement blends smoothly across directions and idle", PlayerMovementBlending),
	("player shuffles their feet while turning in place", PlayerTurnInPlace),
	("XP orbs merge only within fixed short reach without overflow", ExperienceOrbTests.Reach),
	("XP orbs share eight value-based colors and capped size growth", ExperienceOrbTests.Appearance),
	("XP orb presentation rejects invalid values", ExperienceOrbTests.Invalid),
	("fire chance, defaults and upgrade caps", FireRolls),
	("shock progression and immutable settings", ShockTests.Progression),
	("mixed damage effect rolls never retry", ShockTests.Rolls),
	("shock chains respect limits, rolls and unique targets", ShockTests.Chains),
	("shock damage falls linearly to a ten percent floor", ShockTests.Falloff),
	("shock chain validation and timed isolation", ShockTests.Invalid),
	("instant effects may omit chain settings", ShockTests.OptionalChains),
	("plasma rare offers unlock capped additive progression", PlasmaTests.Progression),
	("plasma mixed rolls preserve selection and failure semantics", PlasmaTests.Rolls),
	("plasma impact integration preserves crits and nonplasma effects", PlasmaTests.Impacts),
	("plasma instability consumes three independent live charges", PlasmaTests.Charges),
	("plasma instability rejects other effects and invalid lifetimes", PlasmaTests.InvalidCharges),
	("explosion defaults and enemy-only bullet isolation", ExplosionTests.Catalog),
	("explosion enemy uses a short serialized warning without damage or range changes", ExplosionTests.EnemyTiming),
	("explosion lifecycle preserves immediate arming, authority and one blast", ExplosionTests.Lifecycle),
	("explosion settings reject mixed behaviors and timed stacks", ExplosionTests.Invalid),
	("independent expiries and exact stacked damage", Expiries),
	("whole-second ticks and partial renewal damage", TickCadence),
	("oldest replacement and attacker credit", Replacement),
	("spread accepts burning targets only below cap", Spread),
	("clearing and advancing cannot repeat damage", Clear),
	("invalid settings are rejected", Invalid),
	("timeline positions, dimming and pipeline boundaries", Timeline),
	("event catalog metadata, callbacks and exact rarity probabilities", EventCatalogTests.Catalog),
	("event slots draw opening and recurring events from configuration", EventCatalogTests.Schedule),
	("event opportunities use independent 90-180 second delays across frame skips", EventCatalogTests.RandomCadence),
	("weather thick fog uses independent slots and scene-authored native fog", EventCatalogTests.ThickFog),
	("weather overcast classification, acquisition and dispatch preserve gameplay", EventCatalogTests.Overcast),
	("weather overcast cloud contrast, seams and late-join fade restoration", FogTests.Overcast),
	("weather and gameplay schedules overlap, filter categories and resume independently", EventCatalogTests.WeatherSchedules),
	("client fog envelope resumes at replicated ages and expires", FogTests.Envelope),
	("client fog replication and cleanup use a host-owned network object", FogTests.Replication),
	("ambient weather varies, accumulates snow and clears at expiry", WeatherTests.Envelope),
	("ambient weather late-join state, host lifecycle and local cleanup are wired", WeatherTests.Replication),
	("ambient weather snow exposure follows sloped roofs and excludes sheltered ground", WeatherTests.SnowExposure),
	("client round clock, events and end state use a host-owned network object", RoundStateTests.Replication),
	("weapon airdrops use shared uncommon draws without guaranteed arrivals", EventCatalogTests.WeaponAirdrops),
	("rescue survivors use shared opening and recurring Rare events", EventCatalogTests.RescueSurvivors),
	("survivor formation preserves distinct slots through player movement", SurvivorTests.Formation),
	("event slots own timing, rarity weights and independent cadences", EventCatalogTests.Slots),
	("event slots redistribute empty rarity weights", EventCatalogTests.EmptyRarities),
	("fixed events guarantee one boss at five minutes without random draws", EventCatalogTests.FixedEvents),
	("fixed event reservations skip collisions and retain exact boundaries", EventCatalogTests.Reservations),
	("a new host resumes the schedule without repeating events or rolls", EventCatalogTests.Resume),
	("fixed events reject invalid schedules and overlapping locks", EventCatalogTests.InvalidFixedEvents),
	("event catalog and schedule reject invalid inputs", EventCatalogTests.Invalid),
	("event loot supports fixed and inclusive random counts for every catalog item", EventRewardTests.LootCounts),
	("event XP rewards preserve exact totals in larger orbs", EventRewardTests.Experience),
	("event rewards reject invalid counts, kinds and rolls", EventRewardTests.Invalid),
	("stat history uses half-open 15-second buckets and independent keys", StatHistoryTests.Buckets),
	("stat history carries quiet buckets and final partial totals", StatHistoryTests.Series),
	("stat history handles zero duration, exact boundaries and snapshots", StatHistoryTests.Boundaries),
	("a million stat events retain only bucket aggregates", StatHistoryTests.Volume),
	("level history uses exact-time steps and starting level", StatHistoryTests.Levels),
	("cumulative enemy breakdowns align and sum to the total", StatHistoryTests.Breakdowns),
	("stat history continues on a new host with matching totals", StatHistoryTests.Restore),
	("rejoining players get back every synced progress value", RoundStateTests.PlayerRecord),
	("timeline markers never overlap or lose a moment", TimelineClusterTests.Spacing),
	("a death leads its timeline marker and absorbs the revive", TimelineClusterTests.Deaths),
	("stat history rejects invalid input", StatHistoryTests.Invalid)
};
if (args.Length != 0 && (args.Length != 2 || args[0] != "--filter"))
{
	throw new ArgumentException("Usage: DamageFramework.Tests [--filter <test name substring>]");
}

var selectedTests = args.Length == 0
	? tests
	: tests.Where(test => test.Name.Contains(args[1], StringComparison.OrdinalIgnoreCase)).ToArray();
if (selectedTests.Length == 0)
{
	throw new ArgumentException($"No tests match '{args[1]}'.");
}

foreach (var test in selectedTests)
{
	test.Run();
	Console.WriteLine($"PASS {test.Name}");
}
Console.WriteLine($"{selectedTests.Length} tests passed.");

static void PlayerModelFacing()
{
	foreach (var yaw in new[] { 0f, 90f, 180f, 270f })
	{
		var aim = Rotation.FromYaw(yaw);
		var model = PlayerModelOrientation.ToModelRotation(aim);
		var visibleForward = model * -Vector3.Forward;
		Check((visibleForward - aim.Forward).Length < 0.001f, "The player's visible front must face the aim direction.");

		var facing = PlayerModelOrientation.ToFacingRotation(model);
		var graphModel = PlayerModelOrientation.ToGraphModelRotation(aim);
		var graphVisibleForward = graphModel * -Vector3.Left;
		Check((graphVisibleForward - aim.Forward).Length < 0.001f, "The animated player's visible front must face the aim direction.");
		var graphFacing = PlayerModelOrientation.ToGraphFacingRotation(graphModel);
		foreach (var direction in new[] { Vector3.Forward, Vector3.Left, -Vector3.Forward, -Vector3.Left })
		{
			var worldVelocity = aim * direction;
			var localVelocity = facing.Inverse * worldVelocity;
			Check((localVelocity - direction).Length < 0.001f, "Movement must be measured relative to the visible front.");
			var graphLocalVelocity = graphFacing.Inverse * worldVelocity;
			Check((graphLocalVelocity - direction).Length < 0.001f, "Animated movement must be measured relative to the visible front.");
		}
	}
}

static void HeldWeaponAiming()
{
	foreach (var weaponYaw in new[] { -179f, -90f, 0f, 90f, 179f })
	{
		foreach (var weaponPitch in new[] { -30f, 0f, 30f })
		{
			foreach (var aimYaw in new[] { -179f, -90f, 0f, 90f, 179f })
			{
				var weapon = Rotation.From(
					pitch: weaponPitch,
					yaw: weaponYaw,
					roll: 5f
				);
				var aim = Rotation.FromYaw(aimYaw);
				var correction = PlayerModelOrientation.HeldWeaponAimCorrection(weapon, aim);
				var aimedWeapon = correction * weapon;
				Check((aimedWeapon.Forward - aim.Forward).Length < 0.001f, "The held weapon must point along the aim direction.");
				Check(aimedWeapon.Up.z > 0.99f, "The held weapon must stay upright while aiming.");
			}
		}
	}
}

static void PlayerBodyFacing()
{
	var model = PlayerModelOrientation.ToGraphModelRotation(Rotation.FromYaw(0f));
	foreach (var aimYaw in new[] { 90f, -90f, 179f, -179f })
	{
		var aim = Rotation.FromYaw(aimYaw);
		var turnedModel = PlayerModelOrientation.UpdateGraphBodyRotation(
			modelRotation: model,
			aimFacing: aim,
			delta: 0f
		);
		var body = PlayerModelOrientation.ToGraphFacingRotation(turnedModel);
		var torsoYaw = (aim * body.Inverse).Angles().yaw;
		Check(MathF.Abs(torsoYaw) <= 45.01f, "Torso twist must stay within 45 degrees.");
	}

	var smallAim = Rotation.FromYaw(20f);
	var smallTurn = PlayerModelOrientation.UpdateGraphBodyRotation(
		modelRotation: model,
		aimFacing: smallAim,
		delta: 1f / 60f
	);
	var smallFacing = PlayerModelOrientation.ToGraphFacingRotation(smallTurn);
	var smallOffset = (smallAim * smallFacing.Inverse).Angles().yaw;
	Check(smallOffset > 0f && smallOffset < 20f, "Small aim changes must turn the torso while the body follows smoothly.");

	var wrapModel = PlayerModelOrientation.ToGraphModelRotation(Rotation.FromYaw(179f));
	var wrapAim = Rotation.FromYaw(-179f);
	var wrapTurn = PlayerModelOrientation.UpdateGraphBodyRotation(
		modelRotation: wrapModel,
		aimFacing: wrapAim,
		delta: 0f
	);
	var wrapFacing = PlayerModelOrientation.ToGraphFacingRotation(wrapTurn);
	var wrapOffset = (wrapAim * wrapFacing.Inverse).Angles().yaw;
	Check(MathF.Abs(wrapOffset - 2f) < 0.01f, "Aim must take the short path across the yaw boundary.");

	var backwardsAim = Rotation.FromYaw(180f);
	var settledModel = model;
	for (var i = 0; i < 120; i++)
	{
		settledModel = PlayerModelOrientation.UpdateGraphBodyRotation(
			modelRotation: settledModel,
			aimFacing: backwardsAim,
			delta: 1f / 60f
		);
	}

	var settledFacing = PlayerModelOrientation.ToGraphFacingRotation(settledModel);
	var remainingYaw = (backwardsAim * settledFacing.Inverse).Angles().yaw;
	Check(MathF.Abs(remainingYaw) < 0.01f, "Body must settle facing the cursor.");
	var backwardVelocity = settledFacing.Inverse * (Vector3.Forward * 100f);
	var strafeVelocity = settledFacing.Inverse * (Vector3.Left * 100f);
	var backward = PlayerMovementBlend.Target(backwardVelocity);
	var strafe = PlayerMovementBlend.Target(strafeVelocity);
	Check(backward.x < -0.99f, "Moving away from aim must use the backward animation.");
	Check(MathF.Abs(strafe.y) > 0.99f, "Sideways movement must use a strafe animation.");
}

static void PlayerTurnInPlace()
{
	const float delta = 1f / 60f;
	Check(PlayerMovementBlend.TurnInPlaceTarget(0f) == Vector2.Zero, "A still player must stand idle.");
	Check(PlayerMovementBlend.TurnInPlaceTarget(20f) == Vector2.Zero, "Tiny aim adjustments must not move the feet.");

	foreach (var direction in new[] { 1f, -1f })
	{
		var turnSpeed = 0f;
		for (var i = 0; i < 60; i++)
		{
			turnSpeed = PlayerMovementBlend.SmoothTurnSpeed(
				current: turnSpeed,
				yawChange: direction * 180f * delta,
				delta: delta
			);
		}

		var shuffle = PlayerMovementBlend.TurnInPlaceTarget(turnSpeed);
		Check(shuffle.x == 0f && shuffle.y * direction > 0.4f, "Turning must step the feet toward the turn.");
		Check(MathF.Abs(shuffle.y) < 1f, "A shuffle must stay smaller than a full strafe.");

		for (var i = 0; i < 60; i++)
		{
			turnSpeed = PlayerMovementBlend.SmoothTurnSpeed(
				current: turnSpeed,
				yawChange: 0f,
				delta: delta
			);
		}

		Check(PlayerMovementBlend.TurnInPlaceTarget(turnSpeed) == Vector2.Zero, "The feet must settle after the turn ends.");
	}
}

static void PlayerMovementBlending()
{
	var forwardVelocity = new Vector3(
		100f,
		0f,
		0f
	);
	var leftVelocity = new Vector3(
		0f,
		100f,
		0f
	);
	var diagonalVelocity = new Vector3(
		100f,
		100f,
		0f
	);
	var forward = PlayerMovementBlend.Target(forwardVelocity);
	var left = PlayerMovementBlend.Target(leftVelocity);
	var diagonal = PlayerMovementBlend.Target(diagonalVelocity);
	Check((forward - new Vector2(1f, 0f)).Length < 0.001f, "Forward movement must use the forward clip.");
	Check((left - new Vector2(0f, 1f)).Length < 0.001f, "Left movement must use the left clip.");
	Check((diagonal - new Vector2(1f, 1f)).Length < 0.001f, "Diagonal movement must use its diagonal clip.");

	var rightVelocity = new Vector3(
		100f,
		-1f,
		0f
	);
	var leftOfForwardVelocity = new Vector3(
		100f,
		1f,
		0f
	);
	var rightOfForward = PlayerMovementBlend.Target(rightVelocity);
	var leftOfForward = PlayerMovementBlend.Target(leftOfForwardVelocity);
	Check((rightOfForward - leftOfForward).Length < 0.03f, "Movement must remain continuous across forward.");
	var idleVelocity = new Vector3(
		3f,
		4f,
		50f
	);
	var idle = PlayerMovementBlend.Target(idleVelocity);
	Check(idle.Length < 0.001f, "Small horizontal velocities must target idle.");

	var halfway = PlayerMovementBlend.Smooth(
		current: forward,
		target: left,
		delta: 0.05f
	);
	Check(halfway.x > 0f && halfway.y > 0f, "Direction changes must blend instead of snapping.");
	var oneStep = PlayerMovementBlend.Smooth(
		current: forward,
		target: left,
		delta: 0.1f
	);
	var twoSteps = PlayerMovementBlend.Smooth(
		current: halfway,
		target: left,
		delta: 0.05f
	);
	Check((oneStep - twoSteps).Length < 0.001f, "Movement smoothing must be frame-rate independent.");
	var stopping = PlayerMovementBlend.Smooth(
		current: forward,
		target: idle,
		delta: 0.05f
	);
	Check(stopping.x > 0f && stopping.x < 1f, "Stopping must blend toward idle.");
}

static void Timeline()
{
	var boss = new GameTimelineEvent(
		Seconds: 300f,
		Icon: "star",
		Label: "Boss spawn"
	);
	Check(boss.MinutesUntilView(elapsedSeconds: 0f) == 4, "Pipeline counts minutes until entering view, not spawning.");
	Near(actual: GameTimelineEvent.ViewDurationSeconds, expected: 120f);
	Near(actual: GameTimelineEvent.PastSeconds, expected: 18f);
	Near(actual: GameTimelineEvent.FutureSeconds, expected: 102f);
	Check(boss.MinutesUntilView(elapsedSeconds: 197f) == 1, "A partial minute must round up.");
	Check(!boss.IsInView(elapsedSeconds: 197f), "Future events outside the window belong in the pipeline.");
	Check(boss.IsInView(elapsedSeconds: 198f), "Right edge must be included.");
	Check(boss.MinutesUntilView(elapsedSeconds: 198f) == 0, "In-view events must leave the pipeline.");
	Near(actual: boss.PositionPercent(elapsedSeconds: 198f), expected: 100f);
	Near(actual: boss.PositionPercent(elapsedSeconds: 300f), expected: 15f);
	Check(!boss.IsPast(elapsedSeconds: 300f), "An event at Now must remain bright.");
	Check(boss.IsPast(elapsedSeconds: 300.01f), "An event must dim immediately after passing Now.");
	Near(actual: boss.PositionPercent(elapsedSeconds: 309f), expected: 7.5f);
	Near(actual: boss.PositionPercent(elapsedSeconds: 318f), expected: 0f);
	Check(boss.IsInView(elapsedSeconds: 318f), "Left edge must be included.");
	Check(!boss.IsInView(elapsedSeconds: 318.01f), "Old events must leave the moving window.");
	Check(boss.MinutesUntilView(elapsedSeconds: 318.01f) == 0, "Past events must not return to the pipeline.");
	var lateEvent = boss with
	{
		Seconds = 86400f
	};
	Near(actual: lateEvent.PositionPercent(elapsedSeconds: 86400f), expected: 15f);
	Check(lateEvent.IsInView(elapsedSeconds: 86400f), "The timeline must not have a fixed end.");
}

static void Check(bool condition, string message)
{
	if (!condition)
		throw new InvalidOperationException(message);
}

static void Near(float actual, float expected) =>
	Check(MathF.Abs(actual - expected) < 0.0001f, $"Expected {expected}, got {actual}.");

static DamageEffectSettings Settings(int cap = 1, float duration = 10f, float dps = 5f) =>
	new(GameDamageType.Fire, 0.2f, duration, dps, cap, 0.1f, 120f);

static void Catalog()
{
	Check(ModifierCatalog.All.Select(modifier => modifier.Id).SequenceEqual(Enum.GetValues<GameModifier>()), "Missing or duplicate modifier.");
	var implementedTypes = DamageEffectCatalog.All.Select(effect => effect.Type);
	var expectedTypes = new[] { GameDamageType.Fire, GameDamageType.Electricity, GameDamageType.Explosive, GameDamageType.Plasma };
	Check(implementedTypes.SequenceEqual(expectedTypes), "Fire, electricity, explosion and plasma must be implemented.");
	var picks = new Dictionary<GameModifier, int>();
	int Stacks(GameModifier modifier) => picks.GetValueOrDefault(modifier);
	Check(ModifierCatalog.Get(GameModifier.FireRounds).IsAvailable(Stacks), "Fire unlock must be available.");
	Check(!ModifierCatalog.Get(GameModifier.FireSpread).IsAvailable(Stacks), "Spread must require fire.");
	Check(!ModifierCatalog.Get(GameModifier.FireDamage).IsAvailable(Stacks), "Damage upgrade must require fire.");
	Check(!ModifierCatalog.Get(GameModifier.FireSpreadChance).IsAvailable(Stacks), "Wildfire must require spread.");
	picks[GameModifier.FireRounds] = 1;
	Check(!ModifierCatalog.Get(GameModifier.FireRounds).IsAvailable(Stacks), "Unlock must be one-time.");
	Check(ModifierCatalog.Get(GameModifier.FireSpread).IsAvailable(Stacks), "Spread should unlock.");
	Check(!ModifierCatalog.Get(GameModifier.FireSpreadChance).IsAvailable(Stacks), "Fire alone cannot unlock Wildfire.");
	picks[GameModifier.FireSpread] = 1;
	Check(ModifierCatalog.Get(GameModifier.FireSpreadChance).IsAvailable(Stacks), "Wildfire should unlock.");
	picks[GameModifier.FireApplicationChance] = 2;
	picks[GameModifier.FireSpreadChance] = 2;
	Check(!ModifierCatalog.Get(GameModifier.FireApplicationChance).IsAvailable(Stacks), "Maxed chance must not be offered.");
	Check(!ModifierCatalog.Get(GameModifier.FireSpreadChance).IsAvailable(Stacks), "Maxed spread must not be offered.");
}

static void Offers()
{
	var random = new Random(42);
	foreach (var unlocked in new[] { false, true })
	{
		int Stacks(GameModifier modifier) => unlocked && modifier is GameModifier.FireRounds or GameModifier.FireSpread ? 1 : 0;
		for (int i = 0; i < 1000; i++)
		{
			var offer = ModifierCatalog.RollOffer(Stacks, () => (float)random.NextDouble());
			Check(offer.Count == 3 && offer.Distinct().Count() == 3, "Offers must have three distinct choices.");
			Check(offer.All(modifier => ModifierCatalog.Get(modifier).IsAvailable(Stacks)), "Offered a locked or capped upgrade.");
		}
	}
	var maxed = ModifierCatalog.All.ToDictionary(modifier => modifier.Id,
		modifier => modifier.MaxPicks == int.MaxValue ? 0 : modifier.MaxPicks);
	var options = ModifierCatalog.RollOffer(modifier => maxed[modifier], () => 1f);
	Check(options.Count == Math.Min(8, ModifierCatalog.All.Count(modifier => modifier.IsAvailable(id => maxed[id])))
		&& options.All(modifier => ModifierCatalog.Get(modifier).MaxPicks == int.MaxValue), "Repeatable fallbacks must remain.");
}

static void ExtraOptions()
{
	var random = new Random(73);
	var picks = new Dictionary<GameModifier, int>();
	int Stacks(GameModifier modifier) => picks.GetValueOrDefault(modifier);
	var extra = ModifierCatalog.Get(GameModifier.ExtraOption);
	Check(extra.MaxPicks == 5 && extra.Prerequisites.Count == 0, "More Choices must have five ranks and no prerequisite.");
	foreach (bool unlocked in new[] { false, true })
	{
		picks.Clear();
		if (unlocked)
		{
			picks[GameModifier.FireRounds] = 1;
			picks[GameModifier.FireSpread] = 1;
		}
		for (int rank = 0; rank <= 5; rank++)
		{
			picks[GameModifier.ExtraOption] = rank;
			Check(ModifierCatalog.OfferSize(Stacks) == 3 + rank, "Each rank must add exactly one slot.");
			Check(extra.IsAvailable(Stacks) == (rank < 5), "More Choices must stop appearing at rank five.");
			int eligible = ModifierCatalog.All.Count(modifier => modifier.IsAvailable(Stacks));
			for (int i = 0; i < 1000; i++)
			{
				var offer = ModifierCatalog.RollOffer(Stacks, () => (float)random.NextDouble());
				Check(offer.Count == Math.Min(3 + rank, eligible), "Wrong expanded offer size.");
				Check(offer.Distinct().Count() == offer.Count, "Expanded offers cannot duplicate cards.");
				Check(offer.All(modifier => ModifierCatalog.Get(modifier).IsAvailable(Stacks)), "Expanded offer contains an ineligible upgrade.");
			}
		}
	}
	Check(ModifierCatalog.RollOffer(Stacks, () => 0f).Count == 8, "Fully unlocked rank five must offer eight choices.");
	picks[GameModifier.ExtraOption] = 100;
	Check(ModifierCatalog.OfferSize(Stacks) == 8, "Offer size cannot exceed eight.");
	picks[GameModifier.ExtraOption] = -1;
	Check(ModifierCatalog.OfferSize(Stacks) == 3, "Offer size cannot fall below three.");
}

static void Vacuum()
{
	var vacuum = ModifierCatalog.Get(GameModifier.Vacuum);
	Check(vacuum.MaxPicks == 3 && vacuum.Prerequisites.Count == 0, "Vacuum must have three ranks and no prerequisite.");
	Check(vacuum.Name == "Vacuum" && vacuum.Description == "+50% base XP collection range per pick.", "Vacuum must describe its range increase.");
	Check(vacuum.Rarity == GameRarity.Common, "Vacuum must use the common bucket.");
	Near(vacuum.Amount, 0.5f);
	for (int rank = 0; rank <= 3; rank++)
	{
		int Stacks(GameModifier modifier)
		{
			if (modifier >= GameModifier.AttackDamage)
			{
				return ModifierCatalog.Get(modifier).MaxPicks;
			}
			return modifier == GameModifier.Vacuum ? rank : 0;
		}

		float multiplier = ModifierCatalog.ExperienceCollectionRangeMultiplier(Stacks);
		Near(multiplier, 1f + rank * 0.5f);
		Near(150f * multiplier, 150f + rank * 75f);
		Check(vacuum.IsAvailable(Stacks) == (rank < 3), "Vacuum must stop appearing at rank three.");
		var offer = ModifierCatalog.RollOffer(Stacks, () => 1f);
		Check(offer.Contains(GameModifier.Vacuum) == (rank < 3), "Offers must include eligible Vacuum and exclude capped Vacuum.");
		if (rank == 3)
		{
			var rerolled = ModifierCatalog.RollOffer(
				getModifierPickCount: Stacks,
				random: () => 1f,
				previousOffer: offer
			);
			Check(!rerolled.Contains(GameModifier.Vacuum), "Rerolls must exclude capped Vacuum.");
		}
	}

	Near(ModifierCatalog.ExperienceCollectionRangeMultiplier(_ => 100), 2.5f);
	Near(ModifierCatalog.ExperienceCollectionRangeMultiplier(_ => -1), 1f);
	Near(ModifierCatalog.ExperienceCollectionRangeMultiplier(modifier => modifier == GameModifier.AttackDamage ? 5 : 0), 1f);
	var upgrades = GameStatCatalog.Sections.Single(section => section.Title == "Upgrades");
	var vacuumKey = GameStatKeys.ModifierPicked(GameModifier.Vacuum);
	Check(upgrades.Rows.Single(row => row.Key == vacuumKey).Label == "Vacuum", "The scorecard must include Vacuum.");
}

static void Weights()
{
	var options = new[] { 1, 3 };
	Check(WeightedDraw.Pick(options, optionWeight => optionWeight, 0f) == 1, "First weighted bucket.");
	Check(WeightedDraw.Pick(options, optionWeight => optionWeight, 0.2499f) == 1, "First bucket upper edge.");
	Check(WeightedDraw.Pick(options, optionWeight => optionWeight, 0.25f) == 3, "Second bucket lower edge.");
	Check(WeightedDraw.Pick(options, optionWeight => optionWeight, 1f) == 3, "Inclusive RNG endpoint.");
	bool rejected = false;
	try
	{
		WeightedDraw.Pick(options, _ => 0f, 0f);
	}
	catch (ArgumentOutOfRangeException) { rejected = true; }
	Check(rejected, "Invalid weights must fail explicitly.");
}

static void Rerolls()
{
	int NoPicks(GameModifier modifier) => 0;
	var previous = ModifierCatalog.RollOffer(NoPicks, () => 0f);
	var rerolled = ModifierCatalog.RollOffer(NoPicks, () => 0f, previousOffer: previous);
	Check(ModifierCatalog.HasAlternativeOffer(NoPicks, previous), "A fresh player must have alternative eligible options.");
	Check(rerolled.Count == 3 && rerolled.Distinct().Count() == 3, "Rerolls must keep three distinct cards.");
	Check(rerolled.Any(modifier => !previous.Contains(modifier)), "Repeating the RNG must still change a card.");
	Check(rerolled.All(modifier => ModifierCatalog.Get(modifier).IsAvailable(NoPicks)), "Rerolls cannot bypass prerequisites.");
	var random = new Random(81);
	for (int draw = 0; draw < 1000; draw++)
	{
		var next = ModifierCatalog.RollOffer(NoPicks, () => (float)random.NextDouble(), previous);
		Check(next.Any(modifier => !previous.Contains(modifier)), "A reroll cannot merely reorder cards.");
		Check(next.Distinct().Count() == 3, "Rerolls cannot contain duplicates.");
		previous = next;
	}
	var maxed = ModifierCatalog.All.ToDictionary(modifier => modifier.Id, modifier => modifier.MaxPicks);
	maxed[GameModifier.AttackSpeed] = 0;
	maxed[GameModifier.AttackDamage] = 0;
	maxed[GameModifier.Vitality] = 0;
	int MaxedPicks(GameModifier modifier) => maxed[modifier];
	var onlyOffer = ModifierCatalog.RollOffer(MaxedPicks, () => 0f);
	Check(!ModifierCatalog.HasAlternativeOffer(MaxedPicks, onlyOffer), "With only three eligible cards, reroll must be unavailable.");
}

static void RerollStat()
{
	var section = GameStatCatalog.Sections.Single(section => section.Title == "Upgrades");
	var row = section.Rows.Single(row => row.Key == GameStatKeys.TimesRerolled);
	Check(row.Label == "Times rerolled", "The reroll count needs a readable scorecard label.");
	Check(GameStatCatalog.Sections.SelectMany(section => section.Rows).Count(row => row.Key == GameStatKeys.TimesRerolled) == 1,
		"The scorecard must not duplicate the reroll stat.");
	Check(section.Rows.Count == ModifierCatalog.All.Count + 1, "All existing modifier rows must remain.");
}

static void ExpandedRerolls()
{
	var picks = new Dictionary<GameModifier, int>
	{
		[GameModifier.FireRounds] = 1
	};
	int Stacks(GameModifier modifier)
	{
		return picks.GetValueOrDefault(modifier);
	}

	for (int rank = 1; rank < 5; rank++)
	{
		picks[GameModifier.ExtraOption] = rank;
		var previous = ModifierCatalog.RollOffer(Stacks, () => 0f);
		Check(ModifierCatalog.HasAlternativeOffer(Stacks, previous), "Unlocked expanded offers must have alternatives.");
		for (int draw = 0; draw < 100; draw++)
		{
			var next = ModifierCatalog.RollOffer(
				getModifierPickCount: Stacks,
				random: () => 0f,
				previousOffer: previous
			);
			Check(next.Count == 3 + rank, "Reroll lost bonus choices.");
			Check(next.Distinct().Count() == next.Count, "Expanded reroll duplicated a card.");
			Check(next.Any(modifier => !previous.Contains(modifier)), "Expanded reroll must change the set.");
			Check(next.All(modifier => ModifierCatalog.Get(modifier).IsAvailable(Stacks)), "Expanded reroll bypassed eligibility.");
			previous = next;
		}
	}

	picks[GameModifier.ExtraOption] = 5;
	picks[GameModifier.FireSpread] = 1;
	var fullyUnlocked = ModifierCatalog.RollOffer(Stacks, () => 0f);
	Check(fullyUnlocked.Count == 8, "Fully unlocked rank five must show eight choices.");
	Check(ModifierCatalog.HasAlternativeOffer(Stacks, fullyUnlocked), "Vacuum must add an eligible reroll alternative.");
	picks[GameModifier.Vacuum] = 3;
	foreach (var modifier in ModifierCatalog.All.Where(modifier => modifier.EffectType == GameDamageType.Electricity))
	{
		picks[modifier.Id] = modifier.MaxPicks;
	}
	foreach (var modifier in ModifierCatalog.All.Where(modifier => modifier.Id >= GameModifier.AttackDamage))
	{
		picks[modifier.Id] = modifier.MaxPicks;
	}

	fullyUnlocked = ModifierCatalog.RollOffer(Stacks, () => 0f);
	Check(!ModifierCatalog.HasAlternativeOffer(Stacks, fullyUnlocked), "All seven eligible cards leave no reroll alternative.");

	picks.Clear();
	foreach (var modifier in ModifierCatalog.All.Where(modifier => modifier.Id >= GameModifier.AttackDamage))
	{
		picks[modifier.Id] = modifier.MaxPicks;
	}
	picks[GameModifier.ExtraOption] = 5;
	var allEligible = ModifierCatalog.RollOffer(Stacks, () => 0f);
	Check(allEligible.Count == 5, "Locked effects must leave five eligible choices at rank five.");
	Check(!ModifierCatalog.HasAlternativeOffer(Stacks, allEligible), "Reroll must be disabled when every eligible choice is shown.");
	var noAlternative = ModifierCatalog.RollOffer(
		getModifierPickCount: Stacks,
		random: () => 1f,
		previousOffer: allEligible
	);
	Check(noAlternative.Count == 5 && noAlternative.All(allEligible.Contains), "A full-pool offer cannot invent an alternative.");
}

static void FireRolls()
{
	Check(DamageEffectCatalog.Roll(_ => 0, () => throw new Exception("Locked effects must not draw.")) == null, "Locked fire rolled.");
	var picks = new Dictionary<GameModifier, int> { [GameModifier.FireRounds] = 1 };
	int Stacks(GameModifier modifier) => picks.GetValueOrDefault(modifier);
	DamageEffectSettings Roll(float chance)
	{
		var rolls = new Queue<float>(new[] { 0f, chance });
		return DamageEffectCatalog.Roll(Stacks, () => rolls.Dequeue());
	}
	var fire = Roll(0.4999f) ?? throw new Exception("Below 50% must apply.");
	Check(Roll(0.5f) == null && Roll(0.999f) == null, "Failed proc must stay physical.");
	Near(fire.Duration, 5f);
	Near(fire.DamagePerSecond, 20f);
	Near(fire.ApplicationChance, 0.5f);
	Near(fire.SpreadChance, 0f);
	Check(fire.MaxStacks == 1, "Default cap.");
	picks[GameModifier.FireSpread] = 1;
	picks[GameModifier.FireApplicationChance] = 2;
	picks[GameModifier.FireSpreadChance] = 2;
	picks[GameModifier.FireDuration] = 2;
	picks[GameModifier.FireDamage] = 2;
	picks[GameModifier.FireStacks] = 2;
	var upgraded = DamageEffectCatalog.All[0].Resolve(Stacks);
	Near(upgraded.ApplicationChance, 1f);
	Near(upgraded.SpreadChance, 1f);
	Near(upgraded.Duration, 9f);
	Near(upgraded.DamagePerSecond, 40f);
	Check(upgraded.MaxStacks == 3, "Stack upgrade must raise cap.");
	Near(fire.Duration, 5f);
	Near(fire.SpreadChance, 0f);
	Check(Roll(0.999f) != null, "100% must proc.");
	Check(Roll(1f) != null, "100% must proc even at an inclusive RNG endpoint.");
}

static void Expiries()
{
	var effects = new TimedDamageEffects<string>();
	var totals = new Dictionary<string, float>();
	void Damage(TimedDamageStack<string> stack, float amount) =>
		totals[stack.Source] = totals.GetValueOrDefault(stack.Source) + amount;
	effects.Apply(Settings(2), "first", 0f);
	effects.Advance(5f, Damage);
	effects.Apply(Settings(2), "second", 5f);
	Check(effects.Count(GameDamageType.Fire, 5f) == 2, "Two applications should coexist.");
	effects.Advance(10f, Damage);
	Check(effects.Count(GameDamageType.Fire, 10f) == 1, "First must expire without refreshing second.");
	Near(totals["first"], 50f);
	Near(totals["second"], 25f);
	effects.Advance(20f, Damage);
	Near(totals["second"], 50f);
	Check(effects.Stacks.Count == 0, "No damage beyond expiry.");
	var fractional = new TimedDamageEffects<string>();
	float amount = 0f;
	fractional.Apply(Settings(duration: 0.25f), "source", 0f);
	fractional.Advance(1f, (_, value) => amount += value);
	Near(amount, 1.25f);
}

static void Replacement()
{
	var effects = new TimedDamageEffects<string>();
	effects.Apply(Settings(2), "oldest", 0f);
	effects.Advance(2f, (_, _) => { });
	effects.Apply(Settings(2), "middle", 2f);
	effects.Advance(4f, (_, _) => { });
	effects.Apply(Settings(2), "newest", 4f);
	Check(effects.Stacks.Select(effectStack => effectStack.Source).SequenceEqual(new[] { "middle", "newest" }), "Replace only oldest.");
	Near(effects.Stacks[0].ExpiresAt, 12f);
	Near(effects.Stacks[1].ExpiresAt, 14f);
	var single = new TimedDamageEffects<string>();
	single.Apply(Settings(), "old", 0f);
	single.Advance(5f, (_, _) => { });
	single.Apply(Settings(), "new", 5f);
	Check(single.Stacks.Count == 1 && single.Stacks[0].Source == "new", "Renew default one-stack fire.");
	Near(single.Stacks[0].ExpiresAt, 15f);
}

static void TickCadence()
{
	var effects = new TimedDamageEffects<string>();
	float damage = 0f;
	int ticks = 0;
	void Damage(TimedDamageStack<string> stack, float amount)
	{
		damage += amount;
		ticks++;
	}
	effects.Apply(Settings(duration: 2.5f), "source", 0f);
	effects.Advance(0.5f, Damage);
	Check(ticks == 0, "Fire must not cause a hit reaction every frame.");
	effects.Advance(1f, Damage);
	Check(ticks == 1, "First tick at one second.");
	effects.Advance(1.5f, Damage);
	Check(ticks == 1, "Keep the remaining fractional time.");
	effects.Advance(2f, Damage);
	Check(ticks == 2, "Second tick at two seconds.");
	effects.Advance(3f, Damage);
	Check(ticks == 3, "Expiry pays the final half second.");
	Near(damage, 12.5f);
	effects.Apply(Settings(), "old", 4f);
	effects.Advance(4.5f, Damage, flush: true);
	effects.Apply(Settings(), "new", 4.5f);
	Near(damage, 15f);
	Check(effects.Stacks.Single().Source == "new", "Renewal must preserve damage earned by the old application.");
}

static void Spread()
{
	var target = new TimedDamageEffects<string>();
	Check(target.CanSpreadTo(Settings(), 0f), "Unburning enemy can be infected.");
	target.Apply(Settings(2), "source", 0f);
	Check(!target.CanSpreadTo(Settings(), 1f), "One-stack cap cannot refresh via spread.");
	Check(target.CanSpreadTo(Settings(2), 1f), "Burning enemy below cap can stack via spread.");
	target.Apply(Settings(2), "source", 1f);
	Check(!target.CanSpreadTo(Settings(2), 2f), "Spread cannot replace a full stack.");
	Check(target.CanSpreadTo(Settings(2), 10f), "Expired stacks no longer block spread.");
}

static void Clear()
{
	var effects = new TimedDamageEffects<string>();
	float damage = 0f;
	effects.Apply(Settings(), "source", 0f);
	effects.Advance(1f, (_, amount) => damage += amount);
	effects.Advance(1f, (_, amount) => damage += amount);
	effects.Advance(0.5f, (_, amount) => damage += amount);
	Near(damage, 5f);
	effects.Clear();
	effects.Advance(20f, (_, amount) => damage += amount);
	Near(damage, 5f);
	Check(effects.Stacks.Count == 0, "Clearing must remove all state.");
	var dying = new TimedDamageEffects<string>();
	dying.Apply(Settings(2), "first", 0f);
	dying.Apply(Settings(2), "second", 0f);
	dying.Advance(1f, (_, _) => dying.Clear());
	Check(dying.Stacks.Count == 0, "Death during damage callback must not invalidate enumeration.");
}

static void Invalid()
{
	int failures = 0;
	foreach (var create in new Func<DamageEffectSettings>[]
	{
		() => Settings(duration: float.NaN),
		() => Settings(dps: float.PositiveInfinity),
		() => Settings(cap: 0),
		() => new(GameDamageType.Fire, 2f, 5f, 5f, 1, 0f, 120f),
		() => new(GameDamageType.Fire, 0.2f, 5f, 5f, 1, -0.1f, 120f)
	})
	{
		try
		{
			create();
		}
		catch (ArgumentOutOfRangeException) { failures++; }
	}
	Check(failures == 5, "Invalid settings must fail explicitly.");
}

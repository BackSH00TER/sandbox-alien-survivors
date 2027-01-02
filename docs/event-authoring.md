# Adding a world event

World events use one catalog, shared scheduler implementation, and runtime action registry. Do not add
event-specific clocks, replicated event lists, spawn branches, or retry logic to
[GameManager](../Code/game/GameManager.cs). The boss uses the same event pipeline,
while defeating it remains the match's victory condition.

## 1. Define the event

Append a stable ID to `GameEventKind` in
[GameEventCatalog](../Code/game/events/GameEventCatalog.cs); do not renumber
existing IDs. Add one entry to `AllEvents` with a label, Material Icons glyph,
rarity, and callback dispatching that ID through `IGameEventWorld`. Set
`IsWeather = true` for weather; gameplay is the default. This classification,
not the ID or label, selects the random pool and reservation scope. Set
`RandomEligible = false` for fixed-only events so they never enter rarity draws.
Optionally set `ArrivalMoment` to preserve a specific successful-start message;
otherwise the manager records `"<label> arrived"`.

The weapon airdrop is an existing example:

```csharp
new GameEventDefinition
{
	Id = GameEventKind.WeaponAirdrop,
	Label = "Weapon airdrop",
	Icon = "flight",
	Rarity = GameRarity.Uncommon,
	TryStart = world => world.TryStartEvent(GameEventKind.WeaponAirdrop)
}
```

The manager reads this metadata for the timeline and records the arrival
moment only after the callback succeeds. Do not record that same
arrival again inside the action.

## 2. Implement and register the action

Create a component under [events](../Code/game/events) implementing
`IGameEventAction.TryStart()`. Follow
[GameWeaponAirdropEvent](../Code/game/events/GameWeaponAirdropEvent.cs) for a
delivery or [GameDropshipEvent](../Code/game/events/GameDropshipEvent.cs) for an
event with inspector configuration.

- Require the host and an active round before changing the world.
- Own event-specific settings, validation, placement, and spawning in the action.
- Reuse existing placement and spawning helpers when suitable.
- Log a clear failure and return `false` if the event cannot start. The shared
  manager retries each pending occurrence on a one-second cadence; do not create
  a separate event-start retry clock or return success when nothing spawned.
- Return `true` only after successful creation, so the schedule can mark the
  occurrence and replace its planned timestamp with the actual arrival time.

Register the action in
[GameEventActions.Create](../Code/game/events/GameEventActions.cs), using
`owner.GetOrAddComponent<YourEventAction>()`. This preserves a component authored
on the manager object for inspector overrides. Adding a new event must not
require an event-type branch in the manager.

## 3. Use the shared schedule

Timing and rarity weights belong to `GameEventSchedule.DefaultSlots`, in
[GameEventCatalog](../Code/game/events/GameEventCatalog.cs), not the event action.
Each slot configures its first roll time, minimum/maximum delay, repeat behavior,
and rarity weights. A zero repeat interval makes it one-shot unless
`RepeatAfterDelay` is enabled. That mode uses the sampled arrival timestamp as
the next roll time, including quiet and reserved outcomes. It requires a positive
minimum delay and cannot be combined with a fixed repeat interval.

Gameplay defaults use one repeating slot with a fresh uniform 90-180 second delay for
the first opportunity and each subsequent opportunity. Delays accumulate from
the previous planned opportunity, not the current frame or event completion,
so normal arrivals cannot bunch together through independent window offsets.
Quiet outcomes and boss reservations still skip opportunities, so actual events
may be farther apart. Quiet draws consume a timestamp roll in this mode;
fixed-cadence and one-shot slots retain their existing random consumption.

A slot draws a rarity, then an equally likely event within that rarity. Adding
another Rare definition therefore divides the existing Rare probability among
more events; it does not add another guaranteed event or increase that rarity's
weight. `None` is an explicit Common quiet outcome, not a failed spawn.
Unpopulated rarities are excluded and their weights redistribute across populated
rarities. With the current defaults, Uncommon contains weapon airdrops with a
30% chance per opportunity; Rare splits its 12.5% equally between enemy dropships
and survivor rescues (6.25% each).
Common is now entirely quiet (57.5%); weather no longer consumes gameplay draws.
The combined Rare weight, gameplay cadence and boss reservation remain unchanged.
Weapon airdrops use a separate rarity
bucket so increasing their chance does not also increase enemy dropships.

The host runs another `GameEventSchedule(category: GameEventCategory.Weather)`
using `DefaultWeatherSlots`. It has its own 90-180 second cadence and Common
pool: quiet, thick fog, rain, wind, snow and overcast, equally likely at one sixth each.
`None` is the only shared outcome;
weather cannot select gameplay events and gameplay cannot select weather.
Adding Common weather divides only the weather pool, not gameplay probabilities.
Both schedules publish to the existing replicated timeline and record successful
arrivals through the same path. Their roll deadlines are replicated separately
in `SlotRollSeconds` and `WeatherSlotRollSeconds`, so host handoff resumes each.
On hotloading into a pre-separation round, the weather schedule begins at the
current round time rather than replaying missed opportunities; gameplay retains
its existing clock and pending events.

### Fixed events and reserved times

Add a `GameFixedEvent` to `GameEventSchedule.DefaultFixedEvents` for a guaranteed
one-shot event. Set `Kind` and `StartAtSeconds` (total elapsed round seconds at
which the event is due, not a relative delay), plus optional
`PaddingBeforeSeconds` and `PaddingAfterSeconds` (both default to zero).
The boss defaults to 300 seconds with 30 seconds of padding on either side.
Fixed events appear in the initial replicated timeline without consuming RNG.
Any executable catalog event in the schedule's category can be fixed; it need
not be fixed-only. Cross-category fixed definitions are rejected.

Reservations apply only within their category and include both boundaries.
The gameplay boss reservation never suppresses weather. Zero padding locks only the exact
timestamp; the default boss locks 270 through 330 seconds. A random event whose
drawn timestamp falls in a reservation is skipped, with no reroll or deferral.
Its slot remains consumed and recurring cadence does not shift. Pending random
events with earlier timestamps also cannot start or retry during a reservation;
they may resume afterward. Fixed events bypass this start gate and have their
own per-occurrence retry deadline, so another event's failure cannot delay them.
Reservations remain anchored to planned times even if a fixed start fails.
Already active events and regular enemy spawning are not stopped or despawned.
These locks govern new event starts, not event lifetimes.

Overlapping fixed reservations (including shared endpoints), quiet kinds, and
invalid times/padding are rejected rather than silently displacing a fixed event.
Pass `fixedEvents` to the scheduler constructor to override defaults; pass an
empty list to disable fixed events. To disable all events, pass empty lists for
both `slots` and `fixedEvents`.

Keep `DefaultSlots`, `DefaultWeatherSlots`, and `DefaultFixedEvents` built in their
getters and create the schedulers in host `OnStart`. s&box hotload preserves cached static and component state; a new round
must snapshot the current tuning. Changing defaults does not retune a round
already in progress. Clients consume replicated schedules and never roll events.

## 4. Keep lifecycle and presentation separate

Use a runtime component under [events](../Code/game/events) for movement,
landing, combat, rewards, and cleanup. See
[GameWeaponAirdrop](../Code/game/events/GameWeaponAirdrop.cs) and
[GameDropship](../Code/game/events/GameDropship.cs).

Network-spawn gameplay objects on the host. Replicate state needed by clients,
and keep client-built visual children local and unsaved. Isolate temporary
assembled geometry behind a visual-building method, as
[GameSupplyCrate.BuildPrototypeVisuals](../Code/game/GameSupplyCrate.cs) does,
so replacing it with a real model does not touch gameplay initialization.

For weather, see [GameFog](../Code/game/events/GameFog.cs). The game scene authors
one built-in `Fog` component; the `GameFog` component on the round manager
references it and implements `IGameWeatherAction`. That interface extends
`IGameEventAction` with `bool IsWeatherActive { get; }`, computed from the existing
replicated weather state and its unexpired clock. The manager allows only one
weather event at a time; a busy weather slot retries without affecting gameplay
slots or their retry deadlines. Direct/dev starts must also reject other active
weather through the shared action registry. Do not duplicate weather lifetime
state in the scheduler or clear weather when a gameplay event starts or ends.
Configure the fog's height gradient and color in the editor, and baseline/peak opacity on `GameFog`.
Keep the fog's authored `HeightColor` alpha equal to the baseline for editor previews.
The host creates a lightweight network-spawned `GameFogState` child on the first
successful start. The scene-authored manager uses snapshot networking, which
does not transmit live `[Sync]` changes; keep the active flag and `TimeSince`
clock on this separate network object. Spawn it with `AlwaysTransmit` so global
weather updates do not depend on object visibility. Each peer reads that state and interpolates
the referenced fog's height-color alpha. A late join resumes at the replicated
event age, not at the start of the fade. Do not replace persistent state with a
start-only broadcast, which would miss late joins.

Expiry and round end clear the host-owned active flag and restore baseline.
Disabling or destroying the controller also restores baseline on each peer and
destroys the state child on the host. A subsequent start recreates it. Missing
state always means ambient mist, never an indefinitely active event. Lifecycle
updates run even if the native fog configuration becomes invalid during an event.
There are no custom shaders, generated banks, ground traces, or spawned weather
geometry; the native fog itself remains scene-authored. Missing/disabled height
fog and invalid opacity settings are reported explicitly and fail through the
shared retry path.

### Overcast and moving cloud shadows

[GameOvercast](../Code/game/events/GameOvercast.cs) uses the same weather capacity
and dispatcher, with stable ID 8 (rain, wind and snow use IDs 5-7).
It network-spawns [GameOvercastState](../Code/game/events/GameOvercastState.cs)
with `AlwaysTransmit`; the state itself builds a local native `LightModulator`
on every peer, including late joins. No scene controller reference is required.
Its infinite horizontal plane filters directional light reaching the map with
the engine's `CloudShadows` shader effect and a small seamless transmission texture.
The texture is generated once per occurrence, not uploaded every frame. This is
spatially varying light on receivers, not a sky-only effect or global brightness change.

The replicated age drives both the shader's cloud-time offset (with its camera
clock speed frozen) and the shared 60-second weather envelope: 20 seconds in,
20 at peak, 20 out. Maximum modulation strength is 0.55 to preserve readability;
indirect light and lights below the plane remain unchanged. An active directional
light is required; missing lighting and failed network spawns fail explicitly.
Expiry, round end, state/controller disable and destruction remove the local
plane and dispose its texture. Restarting creates fresh state/presentation.

Overcast never writes sun rotation, intensity, color, sky tint or fog opacity.
Day/night remains the sole baseline writer; native cloud transmission composes
with its current light, and removing the plane reveals the current baseline
without restoring stale captured day values. There are no weather damage,
physics, wind forces or gameplay modifiers.

The focused `--filter weather` checks cover acquisition, unchanged gameplay
draws, spatial texture contrast/seams and fade boundaries. In an isolated host
playing the game scene renamed to `Trello172 Overcast`, run
[OvercastChecks](../Tests/Native/OvercastChecks.cs) through `run_csharp` for actual
dispatcher, overlap, shader-state, expiry, disable/re-enable and round-end checks.
The fixture freezes day/night so its deliberate baseline-change assertions isolate weather.
This native script does not substitute for rendered ground-shadow inspection
or a two-peer late-join test.

Run the scheduling regressions with `--filter event` and `--filter weather`.
Run the focused fog regressions with
`dotnet run --project Tests\DamageFramework.Tests.csproj -p:EngineDirectory=<engine> -- --filter fog`.
These cover the shared fade envelope, scene/source replication contracts, and
cleanup wiring; they do not simulate the engine transport. In a two-peer game,
start fog on the host, compare both fades, join during the plateau and fade-out,
then verify expiry, round end, controller disable/re-enable, and controller
removal restore ambient mist without restarting the event.

For the staged single-host runtime regression, use an isolated editor playing
the actual game scene. After the scene has initialized, rename only the runtime
scene to `Trello168 Weather Separation` and execute
[WeatherSeparationChecks](../Tests/Native/WeatherSeparationChecks.cs) with
`run_csharp`. This intentionally replaces the runtime schedules, pauses natural
enemy spawning, and ends the test round; stop play afterward without saving.
It checks an on-time scheduled delivery while weather retries, natural delivery
expiry, reciprocal weather expiry, direct starts, pre-separation hotload, and
round-end cleanup using production components. This is not a multiplayer
transport or late-join test.

### Ambient rain, wind and snow

[GameWeather](../Code/game/events/GameWeather.cs) registers rain, wind and snow through
the existing scheduler/action registry, without manager branches or physics
changes. The host spawns one always-transmitted
[GameWeatherState](../Code/game/events/GameWeatherState.cs) child containing kind,
active state and event age. At most one weather event may be active, including
native thick fog; weather rejects overlap in either direction. Rain, wind and
snow last 90 seconds; thick fog retains its existing 60-second lifecycle.

Catalog definitions expose `IsWeather` (true only for fog, rain, wind and snow).
Rain/wind/snow actions implement `IGameWeatherAction.IsWeatherActive` by reading
the controller's active child, matching kind and unexpired clock. The manager's
independent weather schedule and shared capacity guard consume this interface;
rain, wind and snow do not change gameplay timing or add event-specific manager branches.

[GameWeatherEnvelope](../Code/game/events/GameWeatherEnvelope.cs) controls
10-second entry/exit fades and a repeating sprinkle/downpour or wind-gust cycle.
Each peer builds at most 256 rain streaks and 16 wind wisps using native
`LineRenderer`s.
Rain streaks retain their world-space birth origin until they fade and recycle.
Moving or teleporting the camera only changes where new drops are born; living
drops do not translate or wrap sideways with it. The 720-unit-per-second fall speed,
streak shape, wind drift, density envelope and weather lifecycle remain unchanged.
Rain sheen and shallow pooled-water detail share the actual
static receiving meshes: no separately traced planes, opaque dark disks or extra
puddle depth writes. The world-space pattern stays anchored while the camera moves
and crosses model seams. Pools only appear on nearly level ground, roads, paths
and driveways, not rooftops or walls. They are cosmetic, not simulated water.
No player, alien or crate is moved, damaged or retuned.

Rain also adds a reversible wet sheen across exposed ground, roads, paths,
driveways and rooftops using [GameWeatherSurface](../Code/game/events/GameWeatherSurface.cs)
and the [wet shader](../Assets/shaders/weather_wet.shader). The same accumulated
wetness clock controls the sheen and puddles: buildup takes 40 seconds and drying
occupies the final 15 seconds. A depth-tested additive PBR pass contributes only
reflected light, preserving the original ground colours and texture instead of
alpha-blending black over them. The subtle continuous sheen becomes smoother in
pooled pockets. Actual scene lights and environment probes supply highlights;
there is no self-illumination, planar reflection or unsupported screen-space
reflection from a translucent surface. The bounded exposure region follows the
camera's ground focus and fades at its edges rather than revealing a hard square.
Sheltered lower surfaces and vertical walls are excluded using the same bounded
sky-exposure map as snow. Original materials are not modified; cleanup restores
the dry map by removing the local overlays.

The tracked `weather_wet.shader_c` must be rebuilt alongside shader source changes:
this renderer can require precompiled shaders, so a successful C# build or
`Shader.Load` alone is not shader/render validation. Run the installed
`ShaderCompiler -slang -rebuild -only weather_wet -assets <rain-build-assets>`
from the engine root, with only the rain shader staged under that build folder's
`shaders` directory. Copy the cooked `weather_wet.shader_c` beside its source.
Keep build staging in the task's own worktree; do not rebuild unrelated shaders.

For the staged single-host wetness regression, rename only an initialized,
isolated runtime scene to `Trello165 Weather Surfaces` and execute
[WeatherSurfaceChecks](../Tests/Native/WeatherSurfaceChecks.cs) with `run_csharp`.
It checks partial/full/drying wetness, mesh-conforming coverage without detached
puddle planes, no added collision,
rain expiry, snow restart, round-end/disable/re-enable/destruction cleanup and
unchanged original materials.
Stop play afterward without saving. Inspect matching dry/wet camera captures
separately; reflective highlights vary with the actual light and viewing angle.

Audio uses a local `SoundStream` with synthesized filtered noise (rain hiss or
wind rush), whose volume follows the same event-age strength. It requires no
third-party recordings. Visuals are local, unsaved and bounded; they are removed
and the audio stream closed on expiry, round end, component disable or removal.
Late joins derive current strength, puddle size and snow coverage from the replicated clock.

Snow adds at most 192 slow, drifting flakes and a quieter wind sound.
Each flake retains its world-space birth origin for its entire fall. The camera
only selects where the next generation is born; moving or teleporting it never
translates living flakes. Drift does not wrap midway through a fall. Flakes fade
at their birth/death boundary before recycling near the current view, so camera
teleports refill gradually rather than popping or stretching existing snow.
Density, drift, fall speed, terrain coating and the event clock remain unchanged.
The focused weather tests exercise moving-emitter invariance and faded recycling.
[SnowMotionChecks](../Tests/Native/SnowMotionChecks.cs) runs the production native
line updates with moving/teleporting cameras and stationary game-scene landmarks,
then checks both rain and snow motion, density, disable/restart, all three weather expiries
and round-end cleanup in a disposable deserialized scene. This deterministic
fixture does not automate player input or verify multiplayer transport.
[GameWeatherSurface](../Code/game/events/GameWeatherSurface.cs) adds a reversible
[snow shader](../Assets/shaders/weather_snow.shader) pass to this map's ground,
roads, paths, driveways, manholes and house models without replacing their materials.
World-space granular patches grow over 60 seconds and melt over the final 20 seconds.
Only upward-facing surfaces at the sky-exposed rendered height receive coating;
vertical walls, undersides and sheltered lower surfaces are excluded. A 64-by-64
height texture covers a 2,048-unit region around camera focus, built from the
actual static model triangles (not simplified physics boxes), with at most 1,024
triangles rasterized per frame and refreshed only after substantial camera movement.
Exposure is approximate at 32-unit resolution, so edges and small overhangs are
not exact. Other maps must explicitly add their static model paths to the selection.
The coating uses local, non-colliding copies of the selected static model meshes
with a depth-tested translucent shader; original materials and renderer passes
are never modified. Snow does not create raised geometry, drifts, footprints,
slippery surfaces or collision changes. Cleanup removes the overlays and releases
the exposure texture.

Run the test executable with `--filter weather`, `--filter event` and
`--filter fog` separately (the runner accepts one name substring).
These tests cover event distribution, presentation envelopes and source lifecycle/
replication contracts, not actual multiplayer transport. In-game verification
must check rain motion, visible puddles, wind wisps/audio, snow on exposed ground
and roofs, sheltered-surface exclusion, late join, expiry and
round/controller teardown. Report missing visual or multiplayer validation
explicitly rather than treating a successful build as rendered evidence.

Record lifecycle moments, such as landing or destruction, through
`GameManager.RecordRoundMoment` on the host when they happen. Stop event activity
when the round ends. Grant rewards only for the intended gameplay condition,
not scene teardown or round-end cleanup. Reuse
[GameLootDrop](../Code/game/GameLootDrop.cs),
[GameLootCatalog](../Code/game/GameLootCatalog.cs), and
[GameExperienceOrb](../Code/game/GameExperienceOrb.cs) for rewards where applicable.

For world pointers, add a target-selection wrapper under
[markers](../Code/game/markers) and render
[GameObjectiveMarker](../Code/game/markers/GameObjectiveMarker.razor).
Supply visibility, target/origin positions, label, icon, and color rather than
duplicating projection, edge clamping, distance rendering, or arrow styling.
[GameWeaponCrateMarkers](../Code/game/markers/GameWeaponCrateMarkers.razor)
shows multiple targets; the dropship and revive-flare wrappers select the nearest.
Preserve s&box Razor's typed bindings, for example `Visible="@(true)"`,
rather than passing literal strings to those properties.
Wire the wrapper into [GameHUD](../Code/game/GameHUD.razor) for the intended
player states. Timeline metadata requires no event-specific HUD layout.

The catalog's definitions and derived indexes are marked `SkipHotload` so
s&box rebuilds them together when event IDs or metadata change. Keep that
attribute on all three static caches; retaining an old index can make a newly
added event fail lookup even after starting a new round.

## Survivor rescue defaults

Rescue uses event ID **9**, appended after the published rain (**5**), wind
(**6**), snow (**7**) and overcast (**8**) IDs. Keep published IDs stable when adding new events
so replicated weather and scheduled-event snapshots retain their meaning.

[GameRescueSurvivorEvent](../Code/game/events/GameRescueSurvivorEvent.cs) adds one
stranded armed human per successful Rare event. It reuses clear-ground crate
placement and requires a complete navmesh path to a living player. Missing
resources, navmesh, or placement fail through the existing scheduler retry.
There is no helicopter set piece, new asset, mandatory guard wave, or extra clock.
The existing horde supplies the surrounding danger.

The green objective marker leads to the survivor. Within 96 units and with clear
line of sight, press the bound **Use** key to recruit them. Rescue takes priority
over weapon pickup when both are available; the shared prompt shows that action.
The same action supports controller input and its glyph; keyboard prompts retain
the keyboard binding when a controller is connected.
The host validates the requesting player's ownership through the player RPC,
round state, distance, sight line, life state, and unclaimed survivor. The first
valid claim wins; repeated or competing requests cannot recruit it again.
The companion itself is the reward, with no rescue XP, item drop, or player
modifier grant. Death and teardown never grant a reward.
Unclaimed survivors are visibly downed using the authored human model's resting
death pose, with their weapon hidden. This is a protected rescue state, not a
zero-health death: helping them up restores normal locomotion and weapon visuals
without changing their configured starting health.

Configure an optional `GameRescueSurvivorEvent` component on the manager object:
`CanDie` defaults to **true**, and `SurvivorHealth` defaults to **100**. The
registry preserves inspector overrides and copies them onto each new survivor.
Waiting/unclaimed survivors are protected regardless of `CanDie`. Mortal
recruited companions can be targeted by enemy melee and ranged attacks and
damaged by enemy death explosions. At zero health they are removed, record
"Companion lost", and cannot be revived. Set `CanDie = false` for an invulnerable
formation. Player/companion bullets never damage other survivors or players;
companions target only `GameEnemy`, not crates or dropships. Existing player
projectile and enemy-projectile targeting otherwise remain unchanged.
Player grenades also spare survivors while retaining their enemy, crate, and
dropship targets. Enemy blasts can damage mortal recruited companions;
companion-origin blasts affect enemies only.
Survivors use the shared enemy-target eligibility and allied collision tag used
by sentries. Their typed firing guard still requires recruitment, but shared
allied shooting does not require mortality, so immortal companions keep firing.
Shared target selection explicitly uses horizontal weapon range for survivors;
sentry range remains three-dimensional.
Mortal recruited survivors display green **SURVIVOR** health bars using their
actual health and maximum health; protected or invulnerable survivors do not.
Health pickups heal the collecting player and each living survivor recruited to
that player's Steam ID, applying the collector's pickup multiplier and each
recipient's own health cap. A full-health player can collect a medkit for injured
survivors, but other players' survivors, unclaimed survivors and dead survivors
are excluded. Passive player regeneration is unchanged. Pickup text includes
health restored to survivors, and recipient discovery is cached at 4 Hz and
invalidated immediately on recruitment.

Each survivor independently receives a uniformly random stock pistol, rifle,
or shotgun at spawn and retains it. Stock weapon cadence, damage, fan, projectile,
model, sound, and shared human locomotion/recoil are reused, without player
modifiers, weapon gifting, matching the leader's weapon, or copying enemy AI.
Companion damage uses the companion as attacker rather than inflating the
leader's existing personal damage/kill counters. Enemies killed by companions
still use their normal death/XP behavior.

Multiple rescues add distinct formation slots in six-person rings around the
rescuer. Destinations translate with player movement, not cursor aim. Companions
follow navmesh paths, move at least 180 units/second (or 120% of the leader's
walk speed), and fire at visible enemies in weapon range without pursuing them
away from the formation. Target selection and destination/path refresh run at
4 Hz per companion; there is no new per-frame scene/target scan. Interaction
searches are on **Use**, the prompt refreshes its search at 5 Hz, and the survivor
marker list at 4 Hz. Dynamic collision and blocked paths can delay following;
there is no teleport-through-walls catch-up.

The host retains network ownership with fixed transfer policy, while the
rescuer's replicated Steam ID/reference identifies the gameplay leader. Survivor
objects pass to a new host, which rebuilds local navigation and reacquires a
rejoining player by Steam ID. While a leader is missing the companion stops
following/firing for up to the existing round's 15-second rejoin grace. If that
expires, or the leader dies, it becomes a protected, recruitable survivor again;
no automatic teammate assignment or duplicate reward occurs. Round end removes
all active survivors and scene changes remove their network objects and local
visuals/navigation. Disabling the component stops its navigation and wish
velocity. Client joins read the current weapon, health, mortality, and leader
state rather than replaying a rescue broadcast.
The recap labels the total **Survivors rescued**, with a person icon for rescue
moments and a person-off icon for losses. Each survivor records its first rescue
only, so rescuing it again after a leader is lost does not inflate the total.

Automated managed tests cover shared scheduling/Rare boundaries, repeated rescue
opportunities, formation geometry, and projectile source contracts. They do not
simulate engine networking or physics. Native acceptance should exercise **Use**
inside/outside range and through a wall, competing/duplicate claims, at least
two recruits, pathing while moving, enemy-only fire, mortal versus immortal
damage, leader death/disconnect/rejoin and host handoff, late join, round end, and
scene teardown. Keep runtime evidence and any unexercised cases explicit in the PR.

## 5. Validate

Extend [EventCatalogTests](../Tests/EventCatalogTests.cs) to cover the new ID,
metadata, callback dispatch, failure propagation, exact rarity/item boundaries,
and opening/recurring slot selection. For fixed events, cover exact times,
padding boundaries, collision skipping without rerolls, catch-up, and invalid or
overlapping reservations. Update probability expectations for other
events sharing its rarity. Keep quiet outcomes, consumed slots, catch-up timing,
and invalid inputs covered. Add reward tests when reward rules change.

Run the existing test executable and full game build:

Install the .NET 11 SDK (not just the runtime) for the current engine assemblies.
After updating s&box, regenerate the solution from the editor so the generated
game/editor projects use the current target framework and engine references.
Do not hand-edit those generated projects; the standalone test project is maintained
in the repository and targets `net11.0`.
The current renderer also migrates legacy custom shaders to its standalone
module format. Keep the upgraded source and matching compiled shader assets
together; `.shader.legacy` files are temporary backups, not project inputs.

```powershell
dotnet run --project Tests\DamageFramework.Tests.csproj -p:EngineDirectory="<s&box install>"
dotnet build Code\alien_survivors.csproj
```

The editor generates the game project. Also verify the actual s&box compile:
engine Razor generation can report errors that the standalone build misses.
In a fresh running round, check successful dispatch, failed-start retries without
duplicate arrivals, timeline entries, lifecycle behavior, pointers, rewards, and
round-end cancellation. Test multiplayer replication when possible, and report
anything not exercised. See [game timeline](game-timeline.md) for current gameplay
tuning and behavior.

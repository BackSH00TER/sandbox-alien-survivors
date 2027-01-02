# Crate map coverage

## Crate audio

Surviving health-damaging attacks play a quiet spatial wooden impact; lethal
attacks play only the existing break sound. Host-authoritative damage emits one
broadcast, with the existing effect repeat limit. Weapon-crate descent and
landing audio use the merged parachute delivery described below, independently
of the impact hook. Airborne crates cannot take health damage.
Both kinds use the same `GameSupplyCrate.OnHealthDamaged` hook with `!isKill`
and no Supply-only filter; the native fixture exercises actual Supply and Weapon
spawns separately. No second weapon-crate damage implementation is needed.
See [sound coverage and source/licensing audit](sound-effects.md).

## Parachute delivery

Initial and replacement supply crates now descend with a rendered cream/green
canopy and suspension cords, using the approved supply-crate model. The host
still reserves each existing slot and approved navigable ground point when
spawning: delivery adds no crates, rerolls, pickup delay after breaking, or
changes to map coverage, loot probabilities and replacement timing.

Normal delivery starts 300 units above the crate's resting center and descends
at 90 units/second. A static box sweep of the entire canopy/crate envelope
shortens the flight beneath roofs and overhangs. Low ceilings that cannot fit
the canopy leave the crate immediately grounded; they do not remove valid
spawn areas or deliver through roofs. No rigidbody, bounce or airborne collider
is added. The stationary network root reserves the ground position, while
each peer moves only the local rendered crate and parachute from the host's
synchronized clock. Only host-confirmed landing enables collision and damage;
shooting/grenades cannot open the crate in flight.

Weapon-event aircraft now release the real approved weapon crate at three
seconds, through the same parachute path (normally two seconds of descent),
rather than a placeholder box that becomes a different crate on landing.
The aircraft's flight, departure and weapon-only loot remain unchanged.
Existing weapon-crate HUD arrows still appear when the crate is ready to break.
Debug spawns use normal delivery; direct callers can explicitly supply
`deliveryHeight: 0f` for an already-grounded crate. No lobby delivery is added.

The quiet falling cue uses an original five-second soft air sample at reduced
volume, covering a normal descent without restarting. Unusually long custom
deliveries replay it without overlapping handles. One lowered grenade-bounce
thud marks landing on each peer that witnessed descent.
Already-grounded late joins do not replay either cue. Landing, disabling,
deletion and round end stop the falling sound and remove the non-networked
parachute. Round restart recreates deliveries through the existing scene reset.
The flight clock follows game time, including pauses. These reused samples
are original project synthesis from `Tools/generate_sounds.py`, not external
recordings or third-party assets.

## Replaced weapon pickups

Picking up a different weapon with **Use** equips it and leaves exactly one
real pickup of the previous valid weapon at the grounded pickup location.
Teammates can collect it immediately through the same interaction. This also
includes the starting pistol; an unarmed player creates no drop. Identical
weapon resources are left unclaimed and do not show an interaction prompt.
Invalid, inactive, out-of-range and already-claimed pickups do not replace
equipment or generate drops.

The replacing player must leave the dropped weapon's 72-unit interaction
range once before collecting it themselves. There is no inventory or weapon
switching system. Weapon resources transfer unchanged; modifiers remain with
each player, as before. Custom weapon overrides retain their resource and
authored world model; weapons without an authored model use catalog prototype
geometry. Replacement-only fallback loot is excluded from crate rolls, so
crate probabilities are unchanged.

Only the host creates/claims drops. A failed drop spawn aborts the replacement
without consuming the new pickup. Drops retain ordinary network spawning,
45-second expiry, blinking and scene/round cleanup. Dropped weapon identity
and self-repickup protection are host-synced.

For native regression checks, create an empty editor scene named
`Trello166 Weapon Replacement`, start play as host, then run
`Tests\Native\WeaponReplacementChecks.cs` with `run_csharp`. It uses real
player prefabs, production equip/spawn methods and native ground traces, and
cleans up its test objects. Two local prefabs are not proof of remote-client
replication, late join or host migration.

## Deployable sentry kits

Supply crates can now drop a **Rare Sentry Kit** through the existing catalog,
magnet, contact collection and single-claim pickup path. Weapon crates remain
weapon-only. One kit can be carried; a full slot leaves further kits unclaimed
for teammates. No new asset, weapon variant, alien gadget or healing station is
included.
Collection uses the shared pickup notification and shows `+1 Sentry`.
For testing without changing drop rates, open the debug panel with **B** and
click **GRANT SENTRY KIT**. It grants one kit through the host's normal inventory
path and is disabled while already carrying one. Close the panel before placing.

The **DeploySentry** action (default T / controller right-stick click) toggles a
placement preview, including while modifier choices are on screen. R / controller
X stays available for modifier rerolls and does not affect placement while choices
are pending. Outside modifier choices, the existing Reload action remains a
placement toggle for backwards compatibility.
Aim the cursor at the ground; green means locally valid, red means invalid.
With a controller, right-stick aim places the preview 144 units ahead, independent
of the equipped weapon's range; the prompts show the active device's bindings.
The bottom-right equipment row shows a sentry slot beside the grenades, with its
placement binding and a carried-kit count of 0 or 1. While placing, status and
confirm/cancel prompts appear above the slot.
**Use** (default F / controller Y) confirms. Normal weapon pickup remains Use
outside placement. Auto-fire and weapon pickup are suppressed while placing.
Use T / controller right-stick click to cancel; Reload also cancels when no
modifier choices are pending. Placement is unavailable in the
debug panel, while paused, or while the pause menu is open in a multiplayer round.
The host recomputes ground, footprint support, reach, line of sight and
clearance; preview color is not authority. Rejected placement retains the kit
and displays an error. Replayed requests cannot reuse a kit or consume a newly
collected kit because requests carry the host-issued kit revision.

Defaults, intentionally small and tunable in `GameSentry`:

- 300 health, 30 operational seconds, 600-unit firing range.
- A cyan health bar above each sentry shows its current/max health using the
  shared target-health UI. It follows damage and disappears on destruction or expiry.
- One 10-damage physical projectile every 0.25 seconds, speed 1200, radius 2.
- Nearest living, damageable enemy in line of sight; selection refreshes at 4 Hz.
- Placement 64–240 horizontal units from the player, at most 48 units above or
  below them, ground normal Z >= 0.9, a 40-unit-square supported footprint with
  at most 6 units of corner-height variation, and 48 units of overhead clearance.
- The sentry is host-owned, stationary and mortal; its bullets cannot damage teammates.
  Damage destruction leaves a small shared explosion: 40 explosive damage in a
  100-unit radius after a 0.1-second warning, respecting walls and normal armor.
  This neutral blast can hurt enemies, players (including the deployer), and
  other damageable allies. Keep clear of a failing turret.
  Timer expiry, round cleanup and disconnect removal do not explode.
  Expiry/destruction grants no extra loot, XP or kit refund. Enemy deaths retain
  their normal rewards.
- Round end and deployer disconnect remove deployed sentries. Deployer death
  alone does not remove one before its timer expires. Unused carried kits are
  not restored on rejoin. There is no sentry salvage or repair mechanic.

Rare contains frag grenades, sticky grenades and sentry kits, equally likely.
Empty Epic/Legendary buckets redistribute
their weights: before the contextual flare roll, effective supply chances are
health 8/17, armor 3/17, reroll dice 3/17 and 1/17 for each Rare item. The configured
40/30/15/10/5 rarity weights and flare priority are unchanged.

Enemy pursuit, spacing, melee and enemy projectile eligibility now use the
shared `GameEntity.CanBeTargetedByEnemies` / `EnemyTargetRadius` opt-in rather
than requiring every target to have a player movement controller. Bosses keep
their player-only stun and use normal melee against a sentry. Autonomous allies
share `GameAlliedCombat` visibility/selection and the ordinary projectile
simulation through `SpawnAlly`; ally bullets damage only enemies and exclude
the shared player/allied collision tag. Enemy death blasts can damage sentries;
player grenades retain their enemy/crate/dropship-only damage mask.
Shooting eligibility is separate from enemy targetability: a valid, active,
living host-owned ally can fire even if configured immortal. Its typed caller
must enforce recruitment and death rules. Shared target selection measures 3D
range by default (sentries); callers needing the existing companion XY contract
can explicitly request `horizontalRange: true` without changing line-of-sight
geometry. All allied physics shapes must use the shared player collision tag.
This PR is independent of the unmerged rescue-survivor work; integration must
adapt that feature to this opt-in and shared attack path, not add another
parallel faction system.

## Shared navigation

This implementation uses the enabled/baked gameplay navmesh and house/
backyard blockers merged in [PR #49](https://github.com/BackSH00TER/sandbox-alien-survivors/pull/49).
It does not build a second reachability system. Without an
enabled navmesh, the spawner logs a warning and retries; it does not fall back
to the old center-only placement or spawn outside the navigable arena.

`GameCrateSpawner` samples `Scene.NavMesh.Bounds` in at most 16 cells per update.
The nominal cell width is 300 units; large maps use coarser cells, capped at
32 per axis, without truncating the map bounds. Each cell asks the shared
navmesh for a random point and accepts it only when navigation reports a
**complete** path from a player spawn (or the spawner if none exists).
Partial paths and disconnected islands do not contribute. The navmesh owns
routes around houses, fenced yards and gaps; there is no custom flood-fill,
neighbor connectivity or short-step path approximation.

Sampled ground still needs a suitable surface and support at all four crate
corners. Actual placement also checks crate/player-height clearance and the
existing 100-unit crate, airdrop and player separation. Weapon airdrops share
this placement helper. Initial and replacement placements draw accepted cells
without replacement before another pass. Failed placement retries after one
second; the existing per-crate respawn delay, loot tuning and host authority
are unchanged.

The serialized `MaxCrates` and `SpawnRadius` retain their names but define
reference density, not a hard placement circle:

`live slots = clamp(ceil(MaxCrates * accepted cell area / (pi * SpawnRadius^2)), MaxCrates, 50)`

Defaults remain five crates per 900-unit-radius area. Area is an approximation:
one successful sample accepts a cell, and a failed random query may miss a small
navigable portion. It is not an exact sum of navigation polygon areas. Discovery
waits while navigation is generating/dirty and rebuilds coverage after an
observed rebuild. Other geometry changes require rebuilding navigation.

## Validation

```powershell
dotnet run --project Tests\DamageFramework.Tests.csproj -p:EngineDirectory="<sbox installation>" -- --filter "crate coverage"
dotnet run --project Tests\DamageFramework.Tests.csproj -p:EngineDirectory="<sbox installation>" -- --filter "crate"
```

The crate selector also covers steady descent without overshoot, exact shortened
landing deadlines, negative peer-clock offsets, old deliveries and invalid speeds.
For native delivery checks, create an empty editor scene named
`Trello174 Crate Delivery`, start play as host, then run
`Tests\Native\CrateDeliveryChecks.cs` through `run_csharp`. It uses the real
production crate/aircraft spawn APIs, rendered approved models, static floor/roof
colliders, normal damage and loot, and the real round-end state. It checks
airborne readiness, landing, one sustained falling sound handle during normal descent,
one landing-thud handle, geometry/audio cleanup, aircraft cargo uniqueness,
already-grounded audio suppression and fresh deliveries after cleanup.
Its test objects are removed in `finally`.

These are staged native host checks, not remote-client or late-join verification.
Sound-handle checks confirm live engine playback state; a silent native recording
is visual evidence only and does not prove captured audible output.

Six managed regressions verify the merged scene enables navigation, includes a
nonempty bake and retains house/backyard blockers. They cover the scene-sized wall/floor envelope and density,
navigation-resolver acceptance, ground heights, bounded mapwide work,
nonrepeating initial/replacement cell passes, and source contracts requiring
real navigation bounds, complete paths and explicit missing-nav warnings.
The unobstructed modeled envelope yields 256 cells/46 slots; this is **not**
a measured result from PR #49's baked mesh.

Managed tests do not execute engine navigation or physics. Runtime review
must confirm the baked mesh loads, outer-quadrant
placements remain reachable, house/backyard blockers are respected, clearance
works, discovery cost is acceptable, and multiplayer replication, weapon
airdrops and delayed replacement still behave correctly. No screenshots or
live-editor verification are implied by managed test/build success.

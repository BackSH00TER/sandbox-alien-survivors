# Enemy population cap

`GameEnemySpawner.MaxEnemies` defaults to 300 and is explicitly set to 300 in
the gameplay scene. It counts active, living, non-boss enemies across the
scene, including descending enemies and dropship reinforcements. Dead bodies
do not occupy slots.

Normal spawning and dropship reinforcements skip creation at capacity and
resume on their normal spawn cadence after a slot becomes available. Missed
spawns are not queued. Boss events bypass the cap, and bosses do not consume
slots.

The gameplay scene starts at one spawn every 1.25 seconds and ramps to one every 0.33
seconds over the first 240 seconds, so pressure keeps rising until just before
the boss arrives at 300 seconds.

Regular enemies land 250-450 units from a random living player, on ground with a
complete walking path to that player. Running along the map edge therefore keeps
meeting new enemies instead of leaving the horde behind. If no spot is found,
they land around the spawner, as the boss always does.

The population cap does not alter enemy AI, physics or corpse lifetime.

## Sequential UFO arrivals

Ordinary cadence spawns share one replicated UFO identity for up to **four**
aliens. Each due spawn still selects its species once and consumes exactly one
enemy slot immediately, even while hidden aboard the ship. There is no separate
spawn-request queue, catch-up burst or multiplication of the original cadence.
Existing descent durations are retained; the next alien starts descending **0.25
seconds** after the previous descent finishes. With the default two-second
descent, the fourth passenger starts descending at most 6.75 seconds after the first;
relative to its own due time the delay is smaller. This intentional bounded
landing delay does not change health, rewards or total spawn consumption.
The shared beam stays continuously lit throughout the delivery, including
the gaps between aliens, and switches off only when the UFO departs.

The UFO reuses its first landing spot only while it still satisfies the
250–450-unit living-player distance and complete navigation-path checks.
Otherwise the due spawn finds a fresh valid position and uses a new UFO.
Ships expire after their last scheduled beam, never wait indefinitely for a
full group, and never invent passengers. Bosses, marked minibosses and landed
dropship reinforcements retain their separate arrivals.

Late joins reconstruct the ship and current beam from host-synchronized
passenger references and synchronized relative descent clocks (not the host's
local absolute clock). Destroying a transport does not spawn
replacements: surviving passengers finish their already scheduled descents
with individual fallback visuals. Round end, round-state replacement and
spawner removal/disable cancel pending passengers and remove the shared visual;
landed enemies are not recreated or removed. Scene reset discards the old
transport and cadence timer. Multiplayer rendering and host migration still
require a real remote-client playtest.

Managed schedule checks:

```powershell
dotnet run --project Tests\DamageFramework.Tests.csproj -p:EngineDirectory="<sbox>" -- --filter "UFO"
```

In an isolated native gameplay host, run `Tests\Native\UfoArrivalChecks.cs`
through the editor's `run_csharp` tool. It exercises the real spawn methods,
shared transport identity, visible second passenger after local-reference
reconstruction, ordinary/reinforcement cap checks including same-frame
initialization, transport loss, round end, round-state replacement, species,
separate boss arrival, failed-prefab consumption, source cancellation and
continuous shared beam strength through arrival boundaries and departure.
The failed-prefab case deliberately logs the missing-prefab error.
It mutates only the runtime scene; stop play afterward.

## Above-target healthbars

The HUD shows a labeled healthbar above every active, damageable boss and
landed alien reinforcement dropship, not just the nearest one. It reads
`GameEntity.Health` and `MaxHealth`, both synchronized from the host, so clients
use the actual current/maximum values, including custom event health.
The fill is clamped to 0–100%; the numeric text shows the health values.
Dead, destroyed, disabled, descending/landing, behind-camera, and offscreen
targets are hidden. Bars also disappear when the round ends.
Each bar also shows the host-synchronized current `Armor` count, including zero.
Armor-only damage refreshes this count even when health does not change.
Armor is separate from the health fill: its per-damage-type blocking costs do
not define a maximum armor value or an additional health pool.
Player and hostile bars reuse the same `GameHealthbar` panel for health fill,
current/maximum text, and armor. `GamePlayerHealthbar` keeps its existing prefab
property, player-only visibility and anchor; `GameTargetHealthbars` owns hostile
selection and anchors. Their established sizes, colors, numeric precision, and
HUD mounting order are retained.

There is currently no separate miniboss enemy class or prefab. Mark any
`GameEnemy` variant with the replicated `IsMiniboss` property to opt it into
this presentation without changing its combat kind, rewards, or spawn rules.
Ordinary enemies are unmarked and do not receive bars. Enemy anchors follow
the controller's body height and world scale; dropship anchors sit above the hull.
No scene or prefab changes are required.

`GameWeaponAirdrop` is a support delivery animation, not a damageable
`GameEntity`. Its aircraft intentionally has **no healthbar** or invented
health. Damageable weapon crates retain their existing separate presentation.

Focused regression command (requires .NET 11 and an s&box installation):

```powershell
dotnet run --project Tests\DamageFramework.Tests.csproj -p:EngineDirectory="<sbox>" -- --filter "target healthbars"
```

In multiplayer, verify simultaneous bosses/minibosses/dropships, host damage
and custom maximum health on a remote client, death/removal, camera edges,
round-end cleanup, and that support airdrop aircraft have no bars.

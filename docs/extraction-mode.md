# Extraction: first playable

The host selects **Survival** or **Extraction** in the lobby before starting.
Changing mode clears each player's ready flag. New Game repeats the current mode;
returning to the lobby lets the host choose again.

Survival retains its scheduled final boss and boss-kill victory. Extraction has
no final boss event, and killing a boss cannot end an extraction round.
This first playable uses its authored rescue/relay/pickup sequence instead of
Survival's random world-event slots, so extra random rescue tasks cannot appear
while the team is trying to evacuate. Independent weather opportunities continue
in both modes, without consuming gameplay slots or adding rescue tasks. Regular
enemies and supply crates remain.

Extraction shares the current combat upgrades, force field, weapon replacement,
and model-backed sentries with Survival. The pause menu blocks local objective
interactions without pausing a multiplayer round; sentry controls appear once
in the shared grenade HUD and use the dedicated deployment action.

## Play loop

The HUD shows five compact tasks: **Rescue survivors**, **Repair communications**,
**Call for extraction**, **Survive**, and **Extract**. Checkmarks and DONE labels
mark completed work; NOW highlights the current task, and open circles mark NEXT
tasks. Only the active task shows repair progress or its countdown. Boarding shows
live player and survivor counts, one contextual Use action (including leaving
pickup), and a reminder that boarded passengers are safe while waiting for teammates.
The required living rescues are fixed at round start to **max(2, connected players)**;
late joins never raise this requirement. Failed results retain the last
active task as FAILED, and a fresh round resets the checklist.

1. Follow the survivor markers and **Use** to rescue the required living survivors. This
   uses the shared rescue event, survivor AI, armed ally and formation system.
   There is no second survivor factory or shelter. One optional extra survivor is
   offered; losses before the pickup call reopen rescue and spawn replacements.
   A repaired radio retains its work. Once called, losses never cancel transport.
2. Reach the **RELAY** marker and hold **Use** for eight seconds total. Work is
   shared, pauses when nobody interacts, and is retained when players move or
   fight. Weapons and grenades continue working.
3. Once the relay is online, deliberately press **Use** there to call pickup.
   Nothing calls it automatically. The pickup circle appears only after this call.
   An assembled helicopter with cabin, doors, skids, main and tail rotors arrives
   after 45 seconds. The marked landing zone and timeline show its ETA.
4. The inbound swarm grows to roughly 2.9 times the normal spawn rate, respecting
   the existing enemy cap. A scaled regular-enemy miniboss reuses existing attacks;
   defeating it does not finish the round.
5. On landing, the team has 25 seconds to board. Living players must physically
   enter the marked ground-level zone and press **Use**. Boarding places them in
   the cabin, disables walking and weapons, and excludes damage/enemy targeting.
   Press Use to exit through a clear door and restore normal combat before departure.
   Being on a roof above the zone does not count. The full 25-second window remains
   open for teammates; boarding never triggers an instant departure.
6. Living recruited survivors inside the zone follow their boarded leader safely aboard.
   If their leader exits, they disembark and follow again without being consumed.
   Their extraction is committed only at departure through the survivor owner's
   idempotent extraction hook, not when they first enter the zone.
7. Departure locks the manifest and ends the round. The scoreboard lists every
   participating player's **ESCAPED** or **LEFT BEHIND** badge in the standings,
   with separate Players escaped, Survivors saved and lost/left-behind cards.
   All players and found survivors extracted is
   complete victory; at least one player escaping with losses is partial victory;
   no player escaping is failure. A full team wipe also fails immediately, using
   the existing rejoin grace period and `ShouldEndWhenAllDead` debug setting.
   Extra rescues are optional for calling pickup, but an extra survivor left at a
   found site still appears in the loss total and produces a partial evacuation.

## State and tuning

`GameExtraction` lives on the always-transmitted, host-owned round network object.
Phase, last active phase at departure, positions, timers, relay progress,
player/survivor manifests and outcome
are replicated; a late joiner sees the current objective and deadline. Phase
deadlines use the round clock. A replacement host requires fresh relay-input
heartbeats and resumes existing objectives instead of rerolling or duplicating
them. Restarting loads a clean scene and fresh round state.

`GameManager` exposes relay duration, pickup ETA, boarding window and zone radius
(default 180 units). Objective placement uses complete navigation paths, flat
ground, landing-footprint clearance and retry rather than placing an inaccessible
radio or helicopter. Spawn pressure is a multiplier over ordinary spawner tuning,
not a permanent modification of the spawner's settings.
Default minimum travel from the fixed round-start position is 900 units, and rescue
sites stay at least 600 units from the relay, pickup and each other. Relay-to-pickup
travel is at least 900 units. Searches use bounded retries with explicit warnings;
no inaccessible fallback position is accepted. Terrain traces ground the survivor's
physics/nav feet, and the authored resting animation's below-origin bounds are
calibrated above those feet, then restored on recruitment.

The relay is an assembled radio case, display and antenna with a matching static
44 x 36 x 56 collision body. Its own collision is excluded from radio interaction
sight checks, not from player/enemy movement. The relay pointer disappears after
repair; the repaired radio remains available for the deliberate call.
Two host-owned door guns use shared allied enemy selection, line-of-sight and
enemy-only projectiles (900-unit range, 8 damage, one shot per side every 0.2 seconds).
They fire only when the inbound transport is near the landing zone or while boarded
teammates await departure. No external or mounted third-party models are required.

Found-survivor totals are a durable manifest of actual discovered entities, not a
historic rescue counter inferred from the current follower population. Only a
successful `TryExtract` increments the extracted total. Death, disconnect,
despawn, round cleanup and failed duplicate calls never count as extraction.

Followers do not automatically transfer to another player when their leader
leaves. The shared survivor system releases them after its 15-second disconnected
owner grace period, and a living teammate can rescue them again with Use.
Disconnected players cannot extract at departure, even while a boarding seat is
temporarily retained for reconnection.

Extraction results show exactly two balanced cards: **Players escaped X/Y** and
**Survivors saved X/Y**. Individual **ESCAPED** / **LEFT BEHIND** badges remain in
the player standings; the cards wrap when there is not enough horizontal space.

## Validation

Run the existing test executable:

```powershell
dotnet run --project Tests\DamageFramework.Tests.csproj -p:EngineDirectory="$env:FACEPUNCH_ENGINE" -- --filter extraction
```

Engine validation additionally needs the exact isolated project: check a fresh
Survival game, rescue/relay/call/board/unboard/depart, a missed pickup, a wipe,
follower death and reassignment, a late join, a host change and New Game. Unit
tests do not simulate the engine's network transport or navigation.

[ExtractionAcceptance](../Tests/Native/ExtractionAcceptance.cs) is an executable
native `run_csharp` method body for an **owned** editor already playing the game
scene in Extraction. It resets the scene and positions characters, so never run
it against somebody's active playtest. It checks actual terrain/animated bounds,
site distances, replacement rescues, radio collision/retained work, default
8/45/25-second timing, cabin damage protection with god mode off, exit/reboard,
real door-gun enemy damage and atomic partial departure. It disables ordinary
enemy spawns and is a scripted acceptance fixture, not manual gameplay or proof
of real multiplayer host migration.

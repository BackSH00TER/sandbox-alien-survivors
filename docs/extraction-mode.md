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
pickup), and a reminder to stay in the zone. One survivor is required to advance;
the checklist does not change the rescue minimum. Failed results retain the last
active task as FAILED, and a fresh round resets the checklist.

1. Follow the survivor marker and **Use** to rescue the stranded survivor. This
   uses the shared rescue event, survivor AI, armed ally and formation system.
   There is no second survivor factory or shelter.
2. Reach the **RELAY** marker and hold **Use** for eight seconds total. Work is
   shared, pauses when nobody interacts, and is retained when players move or
   fight. Weapons and grenades continue working.
3. Once the relay is online, deliberately press **Use** there to call pickup.
   Nothing calls it automatically. A visible helicopter-like transport arrives
   after 45 seconds. The marked landing zone and timeline show its ETA.
4. The inbound swarm grows to roughly 2.9 times the normal spawn rate, respecting
   the existing enemy cap. A scaled regular-enemy miniboss reuses existing attacks;
   defeating it does not finish the round.
5. On landing, the team has 25 seconds to board. Living players must physically
   enter the marked ground-level zone and press **Use**. Press Use again or walk
   outside to leave before departure. Being on a roof above the zone does not
   count. Boarding does not grant invulnerability or prevent combat.
6. Living recruited survivors inside the zone automatically qualify for boarding.
   Their extraction is committed only at departure through the survivor owner's
   idempotent extraction hook, not when they first enter the zone.
7. Departure locks the manifest and ends the round. The scoreboard lists every
   participating player as **EXTRACTED** or **LEFT BEHIND**, plus extracted and
   dead/left-behind survivor totals. All players and found survivors extracted is
   complete victory; at least one player escaping with losses is partial victory;
   no player escaping is failure. A full team wipe also fails immediately, using
   the existing rejoin grace period and `ShouldEndWhenAllDead` debug setting.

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

Found-survivor totals are a durable manifest of actual discovered entities, not a
historic rescue counter inferred from the current follower population. Only a
successful `TryExtract` increments the extracted total. Death, disconnect,
despawn, round cleanup and failed duplicate calls never count as extraction.

Followers do not automatically transfer to another player when their leader
leaves. The shared survivor system releases them after its 15-second disconnected
owner grace period, and a living teammate can rescue them again with Use.
Disconnected players cannot extract at departure, even while a boarding seat is
temporarily retained for reconnection.

## Validation

Run the existing test executable:

```powershell
dotnet run --project Tests\DamageFramework.Tests.csproj -p:EngineDirectory="$env:FACEPUNCH_ENGINE" -- --filter extraction
```

Engine validation additionally needs the exact isolated project: check a fresh
Survival game, rescue/relay/call/board/unboard/depart, a missed pickup, a wipe,
follower death and reassignment, a late join, a host change and New Game. Unit
tests do not simulate the engine's network transport or navigation.

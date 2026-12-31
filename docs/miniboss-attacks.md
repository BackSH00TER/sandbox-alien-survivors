# Miniboss attacks (temporary visuals)

The roster has seven types, with only two promotions per round.
They reuse the approved basic enemy model, with **temporary** colored tints.
Unique replacement models will be supplied by the user; no art imports are needed
to use or test the mechanics.

## Spawns and balance

- At 120 and 240 seconds, the next eligible ordinary spawn becomes a miniboss.
- The replicated round ID deterministically selects two different roster types.
  All seven types can appear across rounds; host changes do not reroll the selection.
- Each opportunity lasts 30 seconds. Full caps or unavailable navigation can delay
  it within that window; missed opportunities expire rather than accumulating.
- Existing fixed-event reservations always veto promotion, including the inclusive
  270–330 second boss reservation. No promotion starts after 270 seconds.
- Promotions replace a regular spawn and count against the existing enemy cap.
  Dropship reinforcements, ordinary prefab tuning/chances, event rarity weights,
  random schedule draws, and the final boss are unchanged.
- Most minibosses have 180 health, 80 pursuit speed, 12 XP, and the existing melee
  fallback. It is not a match-ending boss. Replicated round progress prevents
  respawning an already completed promotion after death or host migration.

## Attacks

Split Arc and Fan Volley wait two seconds after spawning, begin within 420 units, stop moving,
and commit their aim for a 1.1-second warning. They recover for 0.6 seconds and
wait another five seconds before the next special attack.

Special attacks accept a target component only when its object has a player
component. This supports both controller-based and entity-based pursuit targets
without allowing specials to acquire non-player targets.

**Split Arc (cyan):** replaces the old orange circle, which was too similar to
the boss's stun attack. Two separate curved waves expand from the locked firing
position at 240 units/second, from radius 80 to 600. Each curve spans 18–75°
to either side of the firing direction, leaving a 36° central dodge lane.
The gap is offset 30° from the initial target aim: the warning shows where to
move, rather than making the initial standing position automatically safe.
Aim stays fixed throughout the warning and flight. The two warning curves
appear at the target's initial distance; the real waves start near the shooter
and travel outward after the warning.

The visible wave is 12 units thick. Collision sweeps the entire distance
travelled between updates and includes the player's body radius and rounded arc
tips. A player can take at most one 20-damage explosive hit per cast, within
36 vertical units and unobstructed world line of sight. Armor and attribution
use the normal damage pipeline. Other enemies, crates and allied non-player
entities are never targets; solid world cover protects players behind it.

**Fan Volley (purple):** locks three warning rays at −22°, 0°, and +22° relative
to the initial aim. It fires three existing physical enemy projectiles, each
dealing 8 damage, moving at 240 units/second for at most 600 units, with radius 6.
It does not track the player during windup. Existing projectile world collision,
enemy/player filtering, armor, attribution, and round-end cleanup apply.

All attack decisions/damage/spawns are host-only. Attack origin, direction,
deadline, cooldown, charge/wave state and already-hit player IDs replicate.
Death, disabling, hitstun and round end cancel pending attacks and active arc
waves; warnings/waves are local unsaved children destroyed with their component.
The separate Fan Volley projectiles keep their existing bounded lifetime.

## Additional roster

All five new abilities begin within 420 units of a living player. Their warnings
lock their destination, and each special has a five-second cooldown after recovery.
Ordinary melee remains the fallback. They never damage allied NPCs or other enemies.

**Armored Bruiser (yellow):** 240 health, 18 armor, 55 pursuit speed. A one-second
warning stripe precedes a committed 0.8-second charge, followed by 1.5 seconds of
recovery. The charge sweeps a 28-unit radius plus player body size and deals one
16-damage physical hit per player. World geometry stops the charge. A shrinking
yellow ring shows remaining armor; breaking it cancels the charge and forces a
1.5-second recovery. Normal armor costs apply, so rapid hits and explosions wear
it down differently. It does not refill its armor.

**Teleport Hunter (violet):** begins a one-second teleport warning at 70% health,
then again at 35%, at most twice. A marker shows the nearby destination, which
must be reachable, clear, at least 90 units away and still within the fight.
After relocation it fires one existing 8-damage physical projectile toward the
player's committed pre-teleport position. It does not heal. Interrupting a windup
still spends that escape; unavailable navigation delays rather than consumes it.

**Extraction (green):** at 40% health or below, attempts one rescue. An existing
UFO and tractor beam appear over the enemy. It channels for two seconds, then
lifts for one second while still damageable. The remaining ring represents the
damage needed to interrupt: 20 health damage per living player, capped at 80.
Damage accumulates across hits; generic hitstun does not cancel a rescue by itself.
Meeting the threshold drops it back to the original ground position and forces
1.5 seconds of recovery, with no healing or second attempt.

Successful extraction hides the enemy in the ship for 1.5 seconds, heals only
25% of maximum health once, then lowers it to its original position over
0.8 seconds. It is invulnerable only during the brief hidden regeneration phase.
Blocked overhead space postpones the attempt without healing. Killing,
disabling or ending the round cancels it and removes the ship/beam.

**Burrower (orange):** marks a reachable nearby emergence point for one second,
travels underground for 1.2 seconds with a visible ground trail, then becomes
damageable again for a further 0.8-second emergence warning. Moving away avoids
its single 16-damage physical eruption, radius 70 plus player body size. World
line of sight and a 36-unit height tolerance apply. It recovers for 1.2 seconds.
It cannot choose remote, unreachable or substantially different-height ground.
Cancellation restores it to its original position and restores its visibility.

**Shield Bearer (blue):** a visible frontal shield blocks physical hits from a
120-degree frontal arc while it is pursuing. Flanking, explosions, damage-over-time,
and explicit armor-bypassing hits remain effective. Its one-second charge windup,
0.8-second charge and 1.5-second recovery lower the shield, opening a damage window.
The charge uses the same one-hit, body-aware collision and wall stopping as the bruiser.

Ability state, destinations, deadlines, spent escapes/rescue, interruption damage,
armor-break state, hit IDs and original motion state are host replicated.
Local warnings, hidden models and ship/beam visuals follow that state. Disabling
restores the body and removes local visuals; round end and death stop all abilities.

## Verification

Focused executable tests use `--filter miniboss` in the existing damage-framework
test runner. These cover promotion windows/resume/expiry, swept arc boundaries,
rounded tips, body clearance in the gap, height rejection, fan geometry, distinct
repeatable roster selection, teleport thresholds, extraction scaling and shield counters.
They do not prove native physics,
replication, telegraph rendering, or animation.

Native checks should observe both complete warning/impact cycles, move out of the
arc fronts and through the central gap, put a wall between wave origin and player,
kill/disable/stagger a charging enemy, end a round mid-charge, and check a peer
or late join. Record a short isolated-runtime clip when available; identify any
unverified cases explicitly in the PR.

For the new roster, verify charges and armor break, shield front/back/explosive
damage and lowered-shield windows, both teleport thresholds and unreachable
destinations, extraction interruption versus capped healing/return, burrow
visibility/trail/emergence dodges, and death/disable/round cleanup in each phase.

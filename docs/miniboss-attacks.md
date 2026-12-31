# Miniboss attacks (temporary visuals)

The minimum roster is two promoted melee enemies, not a new random spawn pool.
They reuse the approved basic enemy model, with **temporary** cyan/purple tints.
Unique replacement models will be supplied by the user; no art imports are needed
to use or test the mechanics.

## Spawns and balance

- At 120 seconds, the next eligible ordinary spawn becomes a Split Arc miniboss.
- At 240 seconds, the next eligible ordinary spawn becomes a Fan Volley miniboss.
- Each opportunity lasts 30 seconds. Full caps or unavailable navigation can delay
  it within that window; missed opportunities expire rather than accumulating.
- Existing fixed-event reservations always veto promotion, including the inclusive
  270–330 second boss reservation. No promotion starts after 270 seconds.
- Promotions replace a regular spawn and count against the existing enemy cap.
  Dropship reinforcements, ordinary prefab tuning/chances, event rarity weights,
  random schedule draws, and the final boss are unchanged.
- Each miniboss has 180 health, 80 pursuit speed, 12 XP, and the existing melee
  fallback. It is not a match-ending boss. Replicated round progress prevents
  respawning an already completed promotion after death or host migration.

## Attacks

Both attacks wait two seconds after spawning, begin within 420 units, stop moving,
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

## Verification

Focused executable tests use `--filter miniboss` in the existing damage-framework
test runner. These cover promotion windows/resume/expiry, swept arc boundaries,
rounded tips, body clearance in the gap, height rejection and fan geometry.
They do not prove native physics,
replication, telegraph rendering, or animation.

Native checks should observe both complete warning/impact cycles, move out of the
arc fronts and through the central gap, put a wall between wave origin and player,
kill/disable/stagger a charging enemy, end a round mid-charge, and check a peer
or late join. Record a short isolated-runtime clip when available; identify any
unverified cases explicitly in the PR.

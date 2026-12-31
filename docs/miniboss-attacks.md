# Miniboss attacks (temporary visuals)

The minimum roster is two promoted melee enemies, not a new random spawn pool.
They reuse the approved basic enemy model, with **temporary** orange/cyan tints.
Unique replacement models will be supplied by the user; no art imports are needed
to use or test the mechanics.

## Spawns and balance

- At 120 seconds, the next eligible ordinary spawn becomes a Groundburst miniboss.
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

**Groundburst (orange):** fixes a 110-unit ground circle at the target's position.
The outer ring marks its damage footprint; the inner ring fills toward impact.
At impact it deals one 20-damage explosive hit to living players still inside,
within 36 vertical units, with unobstructed line of sight. It does not stun or
damage other enemies, crates, dropships, or allied non-player entities.

**Fan Volley (cyan):** locks three warning rays at −22°, 0°, and +22° relative
to the initial aim. It fires three existing physical enemy projectiles, each
dealing 8 damage, moving at 240 units/second for at most 600 units, with radius 6.
It does not track the player during windup. Existing projectile world collision,
enemy/player filtering, armor, attribution, and round-end cleanup apply.

All attack decisions/damage/spawns are host-only. Attack origin, direction,
deadline, cooldown, and charge state replicate for peer/late-join telegraphs.
Death, disabling, hitstun and round end cancel pending attacks; warnings are
local unsaved children destroyed with their component. Already fired projectiles
keep their existing bounded lifetime.

## Verification

Focused executable tests use `--filter miniboss` in the existing damage-framework
test runner. These cover promotion windows/resume/expiry, burst boundaries and
height rejection, and fan geometry/dodge gaps. They do not prove native physics,
replication, telegraph rendering, or animation.

Native checks should observe both complete warning/impact cycles, move out of the
locked circle and between fan rays, put a wall between burst center and player,
kill/disable/stagger a charging enemy, end a round mid-charge, and check a peer
or late join. Record a short isolated-runtime clip when available; identify any
unverified cases explicitly in the PR.

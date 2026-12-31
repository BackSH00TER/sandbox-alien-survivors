# Crate map coverage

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
```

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

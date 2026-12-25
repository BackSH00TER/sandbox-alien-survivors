# Crate map coverage

`GameCrateSpawner` discovers connected clear ground from a player spawn point
(falling back to its own position). It does not depend on a navigation mesh:
the current game scene has navigation disabled. Discovery advances at most 16
300-unit cells per update and stops at 1,024 accepted cells.

Each connection uses ground traces and a player-height, crate-width swept box,
advancing in steps of at most 40 units so clear endpoints cannot bridge gaps.
Walls, unsupported ground, steep surfaces, ledges and disconnected floors are
rejected. Sampling stays within 18 units of the connected floor height rather
than tracing down from above roofs. Crate footprints require support at all four
corners. Dynamic occupants are excluded from map discovery; actual placement
still checks clearance and the existing 100-unit crate, airdrop and player
separation. Failed placement retries after one second.

The serialized `MaxCrates` and `SpawnRadius` settings retain their names, but
define reference density rather than a hard placement circle:

`live slots = clamp(ceil(MaxCrates × discovered area / (π × SpawnRadius²)), MaxCrates, 50)`

Defaults remain five crates per 900-unit-radius area. The new scene's
5,400-unit floor extends beyond its enclosing walls; only connected interior
ground contributes. Crates draw jittered cells without replacement before
starting another pass, distributing initial spawns and replacements across the
map. The existing per-crate respawn delay, loot tuning and host authority are
unchanged. Weapon airdrops share the same validated placement helper.

Discovery is cached for the spawner's lifetime and assumes static arena geometry. The coarse
grid is deliberately conservative: passages narrower than one cell, slopes or
abrupt stairs may not connect due to the clearance and footprint checks.
Maps requiring those routes should use a finer discovery
grid or a dedicated navigation-based placement system.

## Validation

Run the focused managed regressions without launching an editor:

```powershell
dotnet run --project Tests\DamageFramework.Tests.csproj -p:EngineDirectory="<sbox installation>" -- --filter "crate coverage"
```

They read the current scene's floor, wall colliders, spawn and density settings
to cover arena quadrants and exact density without hardcoding map bounds. They
also cover blocked connections, unsupported gaps, changing ground heights,
nonrepeating initial/replacement cell passes, discovery budgets and the
live-crate cap. In-engine validation
should additionally confirm ground/wall collision, crate clearance, client
replication, airdrops and delayed replacement after breaking a crate.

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

This change does not alter enemy AI, physics, corpse lifetime, or rendering.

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

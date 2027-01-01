# 3D model audit

A review of every 3D model in the game, to plan upgrades for a consistent style
and quality. First written at `cd23c2e` and updated for `main` at `1135811`
(2026-12-31), after the first upgrades landed.

Models were measured in Blender and viewed in the s&box editor with the game's
own lighting. Animations, multiplayer and frame rate were not reviewed. Ratings
are visual judgments; triangle counts and placement numbers are measured.

## Summary

Crates, pickups, guns and the neighborhood now share one look: chunky shapes,
soft edges and clear, saturated color. The biggest remaining mismatch is the
vehicles, which code still builds from stretched boxes and
spheres. The very simple trees come next.

## Done

| Upgrade | Result |
|---|---|
| Supply and weapon crates; health, armor, flare gun and reroll die pickups | Real models made by `Tools/generate_loot_models.py` ([PR 105](https://github.com/BackSH00TER/sandbox-alien-survivors/pull/105)) |
| Sentry turret, its placement preview and its kit | A planted tripod with a separate aiming head, and a folded, strapped version for the kit, made by the same script |
| Pistol, rifle and shotgun colors | Each gun has its own colors and stands out on the road ([PR 106](https://github.com/BackSH00TER/sandbox-alien-survivors/pull/106)) |
| Houses, props, street, streetlamp and UFO colors | One shared palette under sunny daytime lighting (PR 106) |
| Basic enemy color | A mix of its original green and a brighter lime (PR 106) |

## Decided: leave as is

- **Grass:** a flat painted version was tried and the original texture was kept.
- **Ranged, exploding and boss enemy colors:** new colors were tried and the
  originals were kept.

## Target style

- Chunky, slightly exaggerated shapes with rounded or beveled edges.
- Flat color areas from a shared palette, without fine surface detail. The grass is
  the one exception.
- Two to four clear colors per object, with one accent that says what it is.
- Readable from the gameplay camera, which sits about 1,400 units away. Shape and
  color matter more there than small details.

## Priority 1: replace the box and sphere placeholders

![Crates, sentry, UAV, dropship and airdrop plane](images/model-audit/crates-and-vehicles.jpg)

The crates on the left are finished, and so is the sentry, which the picture still shows
as boxes. The UAV, dropship and plane still have no model file. Code assembles them
from `models/dev/box.vmdl` and
`models/dev/sphere.vmdl`.

| Object | Now | Upgrade |
|---|---|---|
| Alien dropship (`GameDropship.cs`) | Two spheres, box engines and struts | Build from the UFO's shapes, hull, trim and glow so it reads as the same alien fleet |
| Airdrop plane and cargo (`GameWeaponAirdrop.cs`) | Plain box plane and box crate | Chunky cargo plane; use `mod_crate_weapon` for the cargo |
| UAV (`GameUavVisual.cs`) | Box body and box rotor blades | Rounded drone body with rotor guards |

XP orbs, the revive flare glow, enemy shots and grenade blasts also use the sphere.
That suits glowing effects, so they can stay.

## Priority 2: trees

| Object | Now | Upgrade |
|---|---|---|
| Large and small trees | 42 triangles each. The large tree is the most-placed model: 104 in the game scene and 47 in the lobby. All are stretched unevenly to look wider, which makes the trunks very thick | Two or three fuller trees built at their final proportions, so they no longer need stretching |

## Finished pickups and guns

![Pickups above, weapon models below](images/model-audit/pickups-and-weapons.jpg)

*Top row, left to right: health, rifle, shotgun, flare gun, armor, die, bat, frag
grenade, sticky grenade, sentry kit, dropped weapon. The block rifle, shotgun and
dropped weapon are unused fallbacks. In play, those pickups show the real models
in the bottom row: pistol, rifle, shotgun, bat. The sentry kit has its own model now
too; the picture shows the old boxes.*

## Priority 3: characters

![Player and enemies](images/model-audit/characters.jpg)

These are shape changes only. The colors stay as they are.

| Object | Now | Upgrade |
|---|---|---|
| Boss | Close to the basic enemy in face, arms and pose, so it reads as a bigger version | A more distinctive outline, such as armor or larger horns |
| Ranged enemy | Good outline, but nothing shows that it shoots | Optional: a shape that hints at it, such as spines or larger hands |
| Basic and exploding enemies | Clear, readable shapes | No rework needed |
| Player | Most detailed character: 8,358 triangles and several colors | No rework needed. It sets the quality bar for the enemies |

Miniboss models are separate work: they are temporary in
[PR 86](https://github.com/BackSH00TER/sandbox-alien-survivors/pull/86).

## Priority 4: neighborhood polish

![Neighborhood from the gameplay camera](images/model-audit/neighborhood.jpg)

| Object | Now | Upgrade |
|---|---|---|
| Streetlamp | 196 triangles and a thin pole | Thicker pole and a chunkier lamp head |
| Cars | One body in red, teal and white | One or two more body types, such as a van or pickup |
| Hedge and fence | Plain but consistent | Optional: a few variations to reduce repetition |

## Keep as is

- All five houses. Their three color variants work well.
- Fire hydrant, flowerbed, grill, basketball hoop, mailbox, pool, trash bin and manhole.
- Roads, driveway and path.
- Crates, finished pickups and the sentry.
- Pistol, rifle, shotgun, baseball bat, bullet, frag grenade and sticky grenade.
- UFO and tractor beam. Use them as the reference for alien technology.

## Technical cleanup

- Use one scale for every model. Character prefabs currently correct it by anything
  from about 0.3 times (boss, exploding) to 39 times (player), and the guns use three
  different import scales (0.45, 0.5 and 0.55).
- Keep editable sources. Only the player and the four enemies have a `.blend` file,
  and only the bat, bullet, grenades, crates, new pickups and sentry have a generator script
  in `Tools`.
- Remove what is unused, after confirming it isn't planned: `mod_grass.fbx`, six
  fence `.fbx` files that have no model (`1x2`, `1x4`, `2x2`, `3x2`, `3x3`, `low`),
  and the unreferenced `mod_suburbs_fence-1x3` model.
- No model has lower-detail versions. At these triangle counts that is fine; revisit
  it only if profiling shows a problem.

## Suggested order

1. Trees.
2. Dropship, airdrop plane and cargo, and UAV.
3. Boss shape.
4. Neighborhood polish and technical cleanup.

For each upgrade, keep the collision size, attachment points (such as `muzzle`) and
animation names the same, and compare before and after from the gameplay camera.

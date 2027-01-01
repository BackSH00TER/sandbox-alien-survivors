# 3D model audit

A review of every 3D model in the game on `main` at `cd23c2e` (2026-12-31), to
plan upgrades for a consistent style and quality. No models are changed here.

Models were measured in Blender and viewed in the s&box editor with the game's
own lighting. Animations, multiplayer and frame rate were not reviewed. Ratings
are visual judgments; triangle counts and placement numbers are measured.

## Summary

The characters and the neighborhood already share a look: chunky shapes, soft
edges and flat, saturated color. Use them as the target. The biggest mismatch is
everything built in code from stretched boxes and spheres, followed by the
single-color guns and the very simple trees.

## Target style

- Chunky, slightly exaggerated shapes with rounded or beveled edges.
- Flat color areas from a shared palette. No photo textures or fine surface detail.
- Two to four clear colors per object, with one accent that says what it is.
- Readable from the gameplay camera, which sits about 1,400 units away. Shape and
  color matter more there than small details.

## Priority 1: replace the box and sphere placeholders

![Supply crate, sentry, UAV, dropship and airdrop plane](images/model-audit/crates-and-vehicles.jpg)

These have no model file. Code assembles them from `models/dev/box.vmdl` and
`models/dev/sphere.vmdl`.

| Object | Now | Upgrade |
|---|---|---|
| Alien dropship (`GameDropship.cs`) | Two spheres, box engines and struts | Build from the UFO's shapes, hull, trim and glow so it reads as the same alien fleet |
| Airdrop plane and cargo (`GameWeaponAirdrop.cs`) | Plain box plane and box crate | Chunky cargo plane; reuse the new weapon crate for the cargo |
| Sentry turret and its kit (`GameSentry.cs`, `GameLootCatalog.cs`) | Four gray and cyan boxes; the kit is two boxes | Tripod, rotating head and barrel; a folded version for the kit |
| Supply and weapon crates (`GameSupplyCrate.cs`) | Box with two bands; the types differ only in color | Beveled crate, with a different shape or emblem for weapons |
| UAV (`GameUavVisual.cs`) | Box body and box rotor blades | Rounded drone body with rotor guards |
| Health, armor and flare gun pickups (`GameLootCatalog.cs`) | Three boxes each | Medkit, vest or shield plate, and a proper flare gun |
| Reroll die (`GameLootCatalog.cs`) | One box and 21 spheres | One rounded die model; this also replaces 22 objects with one |

XP orbs, the revive flare glow, enemy shots and grenade blasts also use the sphere.
That suits glowing effects, so they can stay.

## Priority 2: guns and trees

![Pickups above, weapon models below](images/model-audit/pickups-and-weapons.jpg)

*Top row, left to right: health, rifle, shotgun, flare gun, armor, die, bat, frag
grenade, sticky grenade, sentry kit, dropped weapon. The block rifle, shotgun and
dropped weapon are unused fallbacks. In play, those pickups show the real models
in the bottom row: pistol, rifle, shotgun, bat.*

| Object | Now | Upgrade |
|---|---|---|
| Pistol, rifle, shotgun | 368, 426 and 296 triangles, all in one dark slate color (`mat_weapon`). They nearly disappear against the road and look unlike the two-color bat | Keep the chunky shapes, add two or three colors and a different accent per gun, and make the outlines easier to tell apart |
| Large and small trees | 42 triangles each. The large tree is the most-placed model: 104 in the game scene and 47 in the lobby. All are stretched unevenly to look wider, which makes the trunks very thick | Two or three fuller trees built at their final proportions, so they no longer need stretching |

## Priority 3: characters

![Player and enemies](images/model-audit/characters.jpg)

| Object | Now | Upgrade |
|---|---|---|
| Boss | Strong color, but close to the basic enemy in face, arms and pose, so it reads as a bigger version | A more distinctive outline and some secondary colors or armor |
| Basic enemy | Good shape in a single flat green | Second color on the belly or back; also separates it from the lawn |
| Ranged enemy | Good outline in a single flat purple | An accent that shows it shoots, such as glowing hands or spines |
| Exploding enemy | Clearest enemy design; 1,520 triangles | Light polish only, such as a glow that hints at the explosion |
| Player | Most detailed character: 8,358 triangles and several colors | No rework needed. It sets the quality bar for the enemies |

Miniboss models are separate work: they are temporary in
[PR 86](https://github.com/BackSH00TER/sandbox-alien-survivors/pull/86).

## Priority 4: neighborhood polish

![Neighborhood from the gameplay camera](images/model-audit/neighborhood.jpg)

| Object | Now | Upgrade |
|---|---|---|
| Ground | Grass uses a photo texture beside flat-colored props | Painted or flat-color grass that matches the houses |
| Streetlamp | 196 triangles, thin and nearly black | Thicker pole and a chunkier lamp head |
| Cars | One body in red, blue and white | One or two more body types, such as a van or pickup |
| Hedge and fence | Plain but consistent | Optional: a few variations to reduce repetition |

## Keep as is

- All five houses. Their three color variants work well.
- Fire hydrant, flowerbed, grill, basketball hoop, mailbox, pool, trash bin and manhole.
- Roads, driveway and path.
- Baseball bat, bullet, frag grenade and sticky grenade.
- UFO and tractor beam. Use them as the reference for alien technology.

## Technical cleanup

- Use one scale for every model. Character prefabs currently correct it by anything
  from about 0.3 times (boss, exploding) to 39 times (player), and the guns use three
  different import scales (0.45, 0.5 and 0.55).
- Keep editable sources. Only the player and the four enemies have a `.blend` file,
  and only the bat, bullet and grenades have a generator script in `Tools`.
- Remove what is unused, after confirming it isn't planned: `mod_grass.fbx`, six
  fence `.fbx` files that have no model (`1x2`, `1x4`, `2x2`, `3x2`, `3x3`, `low`),
  and the unreferenced `mod_suburbs_fence-1x3` model.
- No model has lower-detail versions. At these triangle counts that is fine; revisit
  it only if profiling shows a problem.

## Suggested order

1. Agree on the final look. The toon shading and outline experiment on the local
   `explore/visual-style` branch would change materials on most models, so decide
   on it before painting new ones.
2. Crates and pickups: seen constantly and simple to make.
3. Guns, then trees.
4. Sentry, UAV, dropship and airdrop plane.
5. Boss and enemy colors.
6. Neighborhood polish and technical cleanup.

For each upgrade, keep the collision size, attachment points (such as `muzzle`) and
animation names the same, and compare before and after from the gameplay camera.

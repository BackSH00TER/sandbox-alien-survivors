# Damage effects

Fire, electric shock, plasma and explosion share `DamageEffectCatalog` and immutable
`DamageEffectSettings`. Fire, shock and plasma are player-unlockable; explosion is
enemy-only. Only catalog entries with an owned `Unlock` participate in bullet
rolls. Poison and ice remain reserved and are not implemented or offered yet.

Fire now plays an ignition cue on the first live burn application, not every
stack or damage tick. Shock arcs play a short electric cue at their endpoint,
limited by the existing effect throttle. Plasma rupture and explosion audio
remain unchanged. See [sound coverage and source/licensing audit](sound-effects.md).

## Rare alien plasma

Plasma is a separate `GameDamageType.Plasma` channel, not renamed fire or shock.
It uses the existing single-effect bullet draw and host-side damage pipeline.
All five alien-tech upgrades are **Rare**, sharing the existing 10% Rare bucket
with More Choices; Common remains 90%. Items within a selected bucket remain uniform.
Before unlocking plasma, its four tuning upgrades are ineligible. Unlocking it does
not make other effects rarer until plasma actually joins that player's bullet draw.

| Upgrade | Prerequisite | Benefit | Pick cap |
| --- | --- | --- | --- |
| Alien Plasma Rounds | None | 25% of selected plasma bullets add 15 impact damage and a 3-second charge; 3 live charges rupture for 30 bonus damage | 1 |
| Plasma Containment | Alien Plasma Rounds | +25 percentage points application chance | 3 |
| Focused Plasma | Alien Plasma Rounds | +5 plasma impact damage | 4 |
| Unstable Core | Alien Plasma Rounds | +10 plasma rupture damage | 3 |
| Persistent Charge | Alien Plasma Rounds | +1 second charge lifetime | 3 |

Conservative starting values are tunable in `DamageEffectCatalog`; increments,
caps, rarity, prerequisites and presentation live in `ModifierCatalog`. At the
caps, plasma deals 35 extra damage with 100% application **when plasma is selected**.
Its draw weight is 1, like fire and shock. With all three unlocked, each is selected
one third of the time; a failed application does not retry another type.
Plasma projectiles are white-hot energy bolts with a violet halo and short trail,
not recolored metal bullets. One or two live charges orbit and pulse around the
enemy. The third collapses a violet ring into a sharp white flash with an original
alien crackle; it does not explode or damage nearby targets. Upgrade cards retain
the Plasma category and existing blue Rare accents.

The normal physical bullet hit is preserved. Plasma adds one separately armored
impact to surviving enemy targets only, with the original attacker and Plasma stat
credit. `GameEntity.PlasmaArmorCost` defaults to 1, like physical/fire/electric
hits; normal partial armor overflow, invulnerability and death rules still apply.
Each accepted plasma impact adds a charge only if the enemy survives the physical
and plasma impact and can still take damage. Armor-blocked impacts can charge;
invulnerable targets cannot. Charges expire independently, so another hit never
refreshes old charges. Three live charges are consumed immediately for one
single-target Plasma rupture. No delayed damage is paid on expiry.
Charges are shared per target across players; the triggering hit's current
rupture upgrades, captured crit multiplier and attacker determine the rupture
damage and stat/kill credit. Each contributing hit keeps its own charge lifetime.
Impact and rupture are separately armored hits, with normal overflow. A lethal
impact cannot trigger an additional rupture. Death, disable and round end clear
charges; host-synced charge counts drive local visuals on every peer.
There is no armor bypass, burn, timed damage stack, spread, chain or area damage.
Modifier ranks remain additive and capped: maximum 60 base rupture damage and
6-second charges. These tunable defaults reward repeated hits without runaway damage.

The bullet's captured critical multiplier scales both plasma impact and rupture damage, just as
it scales fire and shock. Heavy Rounds and Power Shot still affect physical bullet
damage, not the extra effect damage. Like other effects, plasma upgrades resolve
on the host at impact; bullets retain their rolled effect type and original crit.
No new weapon or enemy consumer is required.
Effect and stat catalog backing fields rebuild on hotload so newly added damage
types and modifier-history rows do not retain the previous catalog snapshot.

Focused checks: run the existing test executable with `--filter plasma`; catalog,
rarity, shot and existing fire/shock tests cover shared-pipeline regressions.

### Upgrade card text layout

Upgrade cards keep their 180px width, 10px gaps, existing fonts, rarity styling,
keys and controller highlight. Their height is a **minimum** of 202px rather than
a fixed clipping constraint. A row stretches to its tallest card. The bottom
60px is reserved for rank pips and the key; pips sit 40px above the bottom.
Names, stat rows and labels are bounded by the card content width and can wrap.
No information is truncated or hidden, and no font sizes are reduced.

The native reproduction uses the real Plasma Containment card at its final
75% to 100% upgrade, alongside Persistent Charge, Alien Force Field (including
the full recharge detail), and Vitality. Before the fix its stat label overlaps
the pips; after the fix the full label is above them:

| Actual native viewport | Before overlap | After overlap | After label-to-pip gap |
| --- | ---: | ---: | ---: |
| 1280 x 720 | 7px | 0px | 6px |
| 1920 x 1080 | 10px | 0px | 10px |
| 2560 x 1440 | 14px | 0px | 12px |
| 3440 x 1440 | 14px | 0px | 12px |

`Tests/Native/ModifierCardLayoutChecks.cs` is a `run_csharp` method-body fixture,
not part of the standalone test executable. Run it only in an isolated editor's
playing `game` scene as host, with a living local player protected from enemies
(the existing debug God Mode is suitable). Pass its absolute path to the
engine CLI's `run_csharp` tool, targeting that editor's exact PID.
It temporarily offers all 36 catalog cards at each of those **actual viewport
resolutions**, checks complete text bounds and text-layout size, label/pip/key
separation, neighbor gaps, and eight-choice wrapping into two rows. It restores
the player's offers/stacks and free viewport sizing in `finally`.

The fixture also exercises production controller-focus cycling and the same
click event used by controller confirmation to apply Plasma Containment.
Physical controller input and device-specific glyphs were not tested: no
controller was connected. First-level offer eligibility is a separate change;
this fix does not modify progression or selection logic.

The original rupture sound is a deterministic synthesized mono waveform, not a
third-party recording. Regenerate it with ffmpeg from the repository root:

```powershell
ffmpeg -f lavfi -i "aevalsrc=0.3*sin(2*PI*(600*t+1800*t*t))*exp(-5*t)+0.15*sin(2*PI*2300*t)*sin(2*PI*73*t)*exp(-8*t)+0.25*sin(2*PI*(160*t-100*t*t))*exp(-9*t):s=44100:d=0.5" -af "afade=t=in:d=0.005,afade=t=out:st=0.45:d=0.05" -ac 1 -c:a pcm_s16le -y Assets\sounds\plasma_rupture.wav
```

## Explosion behavior

Explosion uses the existing `Explosive` damage type for armor and statistics.
Its catalog defaults and shipped exploding-enemy prefab use a 1.5-second fuse,
100-unit radius and 40 blast damage. The warning ring and pulsing light provide
a short escape window without the former 3-second wait.
`Duration` is the actual fuse, `InstantDamage` is the damage at detonation, and
`BlastRadius` distinguishes area explosions from instant chains and timed stacks.
Explosions never tick damage, spread fire-style stacks, or chain shock-style hops.
A zero-duration fuse detonates on the first fixed update after the minimum
0.1-second warning.

`GameExplosionEffect.Apply` attaches the reusable effect to an origin object.
The exploding enemy captures its existing prefab-tunable fuse, radius and damage
into these shared settings immediately on death, then attaches the effect to its
corpse. The fuse runs independently of the ragdoll; it never waits for the body to
settle or the corpse hold time before detonating.
The warning stays where the enemy died, and the corpse is removed 0.4 seconds after the
blast (or immediately on round end), preserving the existing behavior.
Other callers can leave the origin alive; only the effect and its visual are
removed. `GameEnemy.ApplyDamageEffect` also dispatches explosion settings through
this same implementation without destroying a surviving target.

The host applies one full-damage hit to each active, living, damageable enemy or
player within the radius. Walls block the blast; living entity hierarchies and the
origin hierarchy do not obstruct it. Targets are snapshotted before damage can
spawn additional corpses. Client-visible warning rings and lights use synchronized
fuse/detonation state. An optional attacker supplies damage credit; death explosions
remain uncredited, as before.

An explosion whose attacker is a player hits enemies, supply crates and landed
dropships, never players, and draws enemy aggro. Its ring is blue; red rings are
the ones players must avoid.

Explosion has no player unlock or modifiers and cannot enter bullet rolls, so
fire/shock selection probabilities and projectile colors are unchanged when plasma
is not unlocked.

## Grenades

`GameGrenadeCatalog` defines both grenades. Each has its own button and is thrown at
the cursor: `ThrowFrag` (Q or left trigger) and `ThrowSticky` (E or right trigger).
Weapon pickup (`Use`) is F, or Y on a controller. `GameGrenadeHud` shows both counts
and buttons in the bottom-right corner. With a controller, throws land on the first
enemy along the aim, or 300 units out. Each type is carried separately, up to four,
and counts persist through death, revive and rejoining. Damage modifiers do not
affect grenades.

| Grenade | Damage | Radius | Fuse after first impact | Behavior |
| --- | ---: | ---: | ---: | --- |
| Frag | 100 | 160 | 0.8 s | Bounces off enemies and the world, then rolls to a stop |
| Sticky | 200 | 110 | 1.2 s | Holds onto the first enemy, crate, dropship or surface it touches |

The owner requests a throw and the host simulates it (`GameGrenade`), capped at 600
units. The first impact attaches the shared `GameExplosionEffect`, which owns the
fuse, ring and blast. A stuck grenade follows its target without being parented, so
it still detonates in place if the target is removed first.

## Common combat and survival modifiers

Existing Rapid Strikes (+50% base attack rate, capped at 5 picks) and
Vitality (+100 maximum health and healing) retain their behavior. The combat and
survival modifiers in this section are all Common; no damage-type conversion
modifiers were added. Alien plasma upgrades above are Rare.
These combat and survival upgrades use explicit `ModifierDefinition` initializers
with individually editable `Rarity` values, currently set to `GameRarity.Common`.
Long Reach has been removed; weapon range stays at the weapon's configured base.
Its synchronized modifier ID (1) is retired without renumbering other modifiers.

Upgrade cards show their rarity name and use matching border, icon, title and
number-key accents: Common is silver, Uncommon green, Rare blue, Epic purple,
and Legendary gold. The green, blue, purple and gold accents follow the XP orb
palette. Hovering preserves the rarity accent. This presentation does not change
rarity weights or modifier eligibility.

| Upgrade | Benefit per pick |
| --- | --- |
| Heavy Rounds | +50% base weapon damage |
| Fleet Footed | +15% base player movement speed |
| Better Medicine | +50% base health pickup healing |
| Regeneration | +2 health/second while alive and the round is in progress |
| Armor Salvager | +50% base armor pickup amount, rounded up |
| Splash Rounds | +50 percentage points splash chance per bullet; capped at 2 picks |
| Bigger Splash | Requires Splash Rounds; +12.5 percentage points of bullet damage as splash, capped at 4 picks (75%) |
| Piercing Rounds | +25 percentage points piercing chance per bullet; capped at 4 picks |
| Deep Penetration | Requires Piercing Rounds; +1 additional pierced enemy |
| Slowing Rounds | One-time unlock; direct hits slow movement by 50% for 2 seconds |
| Bonus Volley | +50 percentage points chance per trigger pull and +1 bonus bullet |
| Power Shot | First pick guarantees double damage every 5th trigger pull; each further pick shortens the interval by 1, capped at 5 picks |
| Critical Chance | +20 percentage points critical chance per bullet; capped at 5 picks with chance clamped to 100% |
| Critical Damage | +50 percentage points critical damage: 200% to 250%, then 300%, with no pick cap |

Every player starts with `CritChance` of 5% and `CritDamage` of 200% (double
normal damage), without needing an unlock. Each bullet, including weapon pellets
and Bonus Volley bullets, rolls independently once on the shooter's client when spawned.
Critical damage multiplies its direct and splash damage, and its fire or shock
effect damage. Pierced hits, all fire ticks and spreading flames, and shock chain
hops retain the original bullet's critical multiplier without rerolling.
Damage, splash, pierce and critical settings stay captured even if the player later
picks another upgrade. Fire and shock settings use the picks owned when the bullet hits.

Player bullets are aimed, simulated and hit-tested by the player who fired them, so
aiming has no network delay. Each hit is reported to the host, which applies all
damage and effects. The host trusts the reported damage. Enemy bullets stay on the host.
The laser and visible bullet run from the muzzle to the reticle, then level along the
bullet's collision path, 36 units above the shooter's feet.
Critical hits do not change effect application/spread/chain chances, duration,
stack limits, range, or damage types. Enemy attacks do not roll critical chance.
Heavy Rounds and Power Shot stack multiplicatively with critical bullet damage;
they still do not increase fire/shock damage.

Stat percentages add against their base, not the previously upgraded value.
Healing stays capped at maximum health and does not revive dead players.
Player health text displays whole numbers, rounded down; fractional health and
regeneration remain unchanged internally, and the health bar still fills smoothly.
Better Medicine affects pickups only, not regeneration, Vitality, or revives.
Players can hold up to 50 armor (`GamePlayer.MaxArmor`), however many Armor Salvager
picks they have. A pickup only fills what is missing, and players at the cap leave
armor for teammates. The first Armor Salvager pick turns a 5-armor pickup into 8.

Splash and piercing each roll once independently when a bullet spawns and capture
their settings for its lifetime. Splash deals 25% of that bullet's damage by
default to **other enemies** within 120 units of each direct enemy hit, using
Explosive damage and respecting walls. It does not trigger effects, slowing,
additional splash, or additional bullets. Heavy Rounds and Power Shots
increase bullet damage and therefore splash damage, not fire/shock effect damage.

Each accepted direct enemy impact with splash produces one brief expanding blue
ring and light flash at the captured impact position, matching player blast colors.
The host broadcasts this cosmetic event once; clients do not also predict it.
It survives a lethal direct hit, appears even with no secondary victims, expires
after 0.4 seconds, and clears on round end or scene teardown. Late joiners do not
replay past splashes. This visual does not apply damage.

The former 100% default and additive upgrades were not fractional tuning. The
conservative default is now 25%; Bigger Splash retains its 50% **base splash**
increase per pick (12.5 percentage points of bullet damage), capped at 75% so
secondary hits stay below the source hit. Critical and power-shot multipliers
are already included in the source bullet damage, not rolled again per victim.

`Tests/Native/SplashChecks.cs` exercises real host upgrade selection, a spawned
weapon projectile, measured secondary health loss, explosive armor overflow,
native wall traces, radius boundaries, lethal and solo impacts, and visible
effect expiration in an isolated playing `game` scene. The deterministic
runner's `--filter splash` checks captured fractions, upgrades and dispatch
contracts. Remote-client and late-join playback require a separate multiplayer
session; a local host run does not verify those endpoints.

A successful piercing bullet can initially hit two enemies (one additional
target); each Deep Penetration pick adds another. It retains full bullet damage
and direct-hit effects on each target, never directly hits the same enemy twice,
ignores corpses, and still stops at walls or crates. Remaining movement in the
physics tick is traced immediately after piercing. Slowing Rounds refreshes its
duration on surviving direct-hit enemies, affects pursuit and ranged wandering,
and does not stop attacks or stack movement reductions.

Bonus Volley rolls once per successful trigger pull, adding its current rank in
bullets to the weapon's normal pellet count on success. Extra bullets keep the weapon's spacing, so they widen
its fan (up to 120 degrees) instead of packing it tighter. The shotgun fires 7 pellets
across 50 degrees; weapons with no spread fire bonus bullets along the same line.
Its chance caps at 100%, but bullet count continues growing.

Melee weapons (`Attack = Melee`, such as the baseball bat) hit the nearest
`SwingTargets` targets within `SwingDegrees` and `Range`, measured to the target's
hitbox. Walls block a swing; crates and other enemies do not. One swing rolls
upgrades once, like one bullet, and applies them to every target hit. Each bonus
bullet widens the swing by 30 degrees (up to a full circle) and adds one target;
a piercing roll adds its extra targets.

Power Shot always doubles all bullet damage in an eligible trigger pull,
then resets the interval. It does not roll a random chance. Only actual trigger
pulls count, not pellets or bonus bullets; progress starts after acquiring the
modifier and survives weapon swaps. Reducing the interval honors existing progress
on the next shot. Shots, regeneration, damage credit, and pickups remain host-authoritative.

The game scene enables `ShouldEndWhenAllDead`, which also defaults to true on new
managers. Solo death opens the summary scoreboard; in multiplayer the round ends
only after every player dies, preserving revives while a teammate remains alive.
Disable the flag only when debugging revives after the entire team is dead.

Fire, electric shock and plasma are playable effects. Poison has a reserved damage-type
entry; explosive and ice entries are preserved. Only entries in `DamageEffectCatalog`
participate in bullet rolls. Other types are not implemented or offered yet.

## Fire progression and tuning

| Upgrade | Prerequisite | Benefit |
| --- | --- | --- |
| Fire Rounds | None | Unlock fire bullets; one-time pick |
| Ignition Chance | Fire Rounds | +25 percentage points bullet chance, up to 100% |
| Lasting Flames | Fire Rounds | +2 seconds per application |
| Hotter Flames | Fire Rounds | +10 damage on impact and per second, per application |
| Layered Flames | Fire Rounds | +1 simultaneous stack |
| Spreading Flames | Fire Rounds | Unlock spread; one-time pick |
| Wildfire | Spreading Flames | +25 percentage points spread chance, up to 100% |

Initial fire: 50% bullet chance, 5 seconds, 20 damage/second, one stack.
A fire bullet also deals one second of burn damage on impact, because enemies often
die before the first tick. Spread starts at 50%, rolled each second and again when a
burning enemy dies, within 120 world units (s&box units are inches).
Defaults and bullet color live in `DamageEffectCatalog`; upgrade increments,
pick caps, prerequisites, effects, presentation and rarity buckets live in `ModifierCatalog`.
Upgrade factory calls use C# named arguments (`stat:`, `amount:`, `prerequisite:`)
to identify each value without introducing a separate options object.
The fire-upgrade factory also accepts an optional `rarity:` override, defaulting
to `GameRarity.Common`; existing fire upgrades retain their Common rarity.
`DamageEffectDefinition.Resolve` adds each matching upgrade's increment multiplied
by its pick count; these player picks are distinct from effect stacks on a target.

## Electric shock progression and tuning

| Upgrade | Prerequisite | Benefit |
| --- | --- | --- |
| Shock Rounds | None | Unlock shock bullets and one possible chain; one-time pick |
| Static Charge | Shock Rounds | +25 percentage points shock bullet chance, up to 100% |
| High Voltage | Shock Rounds | +10 base electric damage before chain falloff |
| Conductivity | Shock Rounds | +25 percentage points chain chance per hop, up to 100% |
| Chain Reaction | Shock Rounds | +1 additional enemy and +60 units chain range per hop |

Initial shock: 50% bullet chance, 10 instant electric damage, and a 50% chance
to chain to one additional enemy within 180 units. Chaining is included in the
initial unlock, not gated behind a separate modifier. All shock modifiers are Common.
Chance upgrades each stop appearing after two picks; the other upgrades repeat.

The shared bullet draw chooses one unlocked effect with equal default weight, then
rolls only that effect's application chance. Owning both fire and shock therefore
splits effect selection 50/50; a failed proc stays physical and never retries.
Projectiles capture immutable settings when fired, including shock upgrades.
As with fire, the physical bullet hit is resolved first; effects apply only if
the enemy survives that hit and remains damageable. Crates do not receive effects.

Shock deals its damage immediately, never creates timed stacks, and uses the
`Electricity` damage type for armor, damage credit and scorecard statistics.
The first target receives full shock damage. Each hop loses 10% of the original
shock damage, not 10% of the previous hit: 100%, 90%, 80%, 70%, and so on.
Damage bottoms out at 10% and stays there for further hops; reaching the floor
does not end the chain. For a base 10-damage shock, hits deal 10, 9, 8, ... 1, 1.
High Voltage increases the original damage before these percentages apply.
Falloff is applied before each target's armor, so armor does not reduce the
starting damage used for later hops. These values are captured with the shot
through `ChainDamageFalloff` and `MinimumChainDamageMultiplier`.
`ElectricArmorCost` defaults to one. Each hop independently rolls its chain chance;
failure ends the chain. Successful hops select the nearest active, living,
damageable, visible enemy in range of the previous target. Walls block chains,
and no target is hit twice by the same shock. One chain means two total targets;
each Chain Reaction pick adds one more possible target and 60 units of hop range
(180 units initially, then 240, 300, and so on). The range bonus is bundled with
the chain-count upgrade, not offered as a separate modifier. Its increment lives
in `DamageEffectDefinition.ChainRadiusPerAdditionalChain`. Lethal shock damage can
still chain: the next target is selected before damage creates a ragdoll or destroys
the current enemy. Eligibility is checked again before each hit, so round end stops damage.

Shock bullets are blue. A host-broadcast, local-only jagged cyan arc flashes at
the initial impact and between chained targets, then removes itself after 0.4 seconds.
This visual lifetime does not delay damage or subsequent chain hops.
No scene or prefab changes are required.

### Central modifier catalog

Loot and modifiers share `GameRarity` IDs and display names through immutable
`RarityBucket` entries. Each catalog owns its own probability table; identical
90%/10% settings do not couple their future balancing. `RarityDraw.Pick` shares
only the mechanics: skip zero-chance buckets, choose a weighted rarity and then a
uniform item, consuming one random roll for each stage. Callers supply the buckets
and candidates; an empty selected bucket fails explicitly rather than retrying.
Loot keeps its static configuration validation and contextual flare pre-roll.
Modifiers remove temporarily empty buckets before calling the helper, preserving
their renormalization policy. Effects, eligibility, distinct offers and rerolls
remain in their respective catalogs.

`ModifierCatalog.All` is the typed source for stable modifier IDs, names, icons,
descriptions, inventory classes, rarity, caps, prerequisites and effect increments.
`ModifierDefinition.ApplyTo` records a stack through `IModifierRecipient`, then runs
any immediate effect callback: Rapid Strikes refreshes the pending attack after
the new stack is recorded, and Vitality grants 100 maximum health and healing.
Passive effects resolve from owned picks using catalog amounts; fire settings
remain in `DamageEffectCatalog`. The player retains its existing synchronized
counters and host/offer validation. Both upgrade panels and the scorecard consume
the same catalog metadata.

Offers start with three distinct eligible modifiers. For each card, first draw a
rarity from `ModifierCatalog.Rarities`, then draw uniformly from that bucket's
remaining eligible modifiers, without replacement. Common is **90%** and Rare is
**10%**; Uncommon, Epic and Legendary are defined at 0% and disabled. More Choices
is the only Rare modifier; all other current modifiers, including Vacuum, are Common.
These are per-card probabilities while both buckets have eligible cards, not
per-offer probabilities. This intentionally changes the old balance: More Choices
used to have weight 0.2 versus 1 per common card (3.85% on the initial first card);
it now has a fixed 10% first-card chance, and a 27.1% chance to appear in an initial
three-card offer. Adding or unlocking Common modifiers no longer dilutes Rare odds.

Before each draw, omit disabled buckets and buckets without remaining eligible
cards, then renormalize the remaining chances. This includes depletion within an
offer, capped upgrades and forced reroll replacements. For example, after selecting
More Choices once in an offer, all remaining cards come from Common. This runtime
eligibility policy differs from loot's static configuration rule: an enabled
modifier bucket still requires at least one configured entry, but all its entries
may temporarily be capped, locked or already offered. Catalog chances must total
100%; malformed catalog data and invalid rolls fail explicitly.

**More Choices** is a rare, prerequisite-free modifier with five ranks:
each pick adds one option to future offers (including queued level-ups), up to eight.
At rank five it stops appearing. If fewer eligible
modifiers exist than the slot count, offers show all eligible modifiers without duplicates.
The host synchronizes the full offer and validates membership before accepting a pick.
Cards wrap into rows, and number keys 1 through the current offer size select a card.
Unlocks and maxed chance upgrades stop appearing. Existing attack speed,
range and vitality upgrades remain repeatable. All prerequisites must be owned;
the host checks both the offer ID and eligibility when accepting a pick.

## Reroll Dice

Crates drop an equally likely number of items between their configured `MinDrops`
and `MaxDrops` (1-3 by default), rolling each item's kind independently. Multiple
pickups are spaced around the crate, while a single pickup stays centered.
Destroyed crates additionally drop 0-3 equally likely XP orbs, each worth 1 XP,
scattered 24-48 units from the crate on the ground plane. This separate roll does
not change the existing loot counts or item probabilities.
Crates can drop an ivory die with dark pips. It joins health, rifle and shotgun in
the equally weighted common pool: each has a 22.5% chance when no flare is rolled,
while armor keeps its separate 10% chance. A flare roll still takes priority.
Walking over a die automatically grants one reroll to that living player. Dice
accumulate for the round, persist through death/revive and weapon changes, and use
the normal pickup range, line-of-sight and expiration rules.

Health, armor, reroll dice and flare drops also use the XP magnet's 150-unit base
attraction range and proximity-based movement speed. Vacuum upgrades increase this
range by 50% per rank, up to 375 units at rank three, just like XP. Loot only moves
toward active, living players with line of sight; its existing contact collection
rules still apply. Only the world blocks that line: enemies, corpses, teammates,
crates and dropships do not. Attraction and contact collection share eligibility checks:
full-health players do not attract health, flares stay put while nobody is dead,
and armor/dice are not attracted to players whose counters are full.
Health drops can still move toward another nearby injured player.
Weapon drops are never attracted or automatically collected and still require
interaction. Magnet flags now live only in `GameLootCatalog`, rather than in
weapon resources or optional spawn arguments.
`GamePickupMagnet` owns the shared base attraction range, cubic speed curve and
XP contact defaults; experience orbs no longer expose or pass per-orb magnet tuning.
Loot retains its larger 32-unit contact radius and 16-unit target height.
Consumables use a host-local sphere trigger to find touching player colliders,
including colliders on child objects. The dedicated
`alien_survivors_loot_collection` collision tag ignores everything by default;
the collision settings allow only trigger contacts with the existing
`alien_survivors_player` physics-shape tag. World geometry, enemies and other
loot therefore do not create collection contacts. The redundant broad
`solid`/`solid` and `trigger`/`solid` pairs are omitted: explicit pairs take
precedence over tag defaults and would override the collection tag's exclusion.
Ordinary solid and trigger contacts retain their corresponding tag defaults.
The host reads contacts into reusable collider/player buffers rather than
allocating a LINQ pipeline and
deduplication set each physics step. The host checks only those contacts for
the existing center-distance, line-of-sight and catalog eligibility rules;
collider overlap alone does not enlarge the collection radius. Resting contacts
are rechecked each physics step, so a full-health/full-counter player can become
eligible without leaving and reentering. Multiple shapes resolve to one player,
and only the first successful grant claims and removes the pickup. Physics
contacts also cover pickups spawned inside a player. Weapons have no automatic
collection trigger. The trigger is not replicated or saved and is disabled or
removed with its pickup component. Magnet targeting still uses the shared magnet
helper; this change removes the separate scene-wide contact-collection scan.
Loot expiration and host-owned claim/destruction replication are unchanged.

Trigger filtering does not remove all physics bookkeeping or guarantee a higher
frame rate. The authored spawner uses five scattered crates with one to three
drops each. A dense thousand-pickup grid is a synthetic stress test, not a
forecast of ordinary crate gameplay; evaluate gameplay-scale cases separately.

#### Native contact regression checks

`Tests/Native/LootPickupChecks.cs` is an s&box `run_csharp` method body, not
part of the deterministic test executable. Run it only in a dedicated playing
host runtime for `local.alien_survivors` with an empty scene named
`Trello86 Pickup Regression` and the current game code/resources loaded.
It refuses an existing round, creates real player-prefab physics shapes and
production pickups, waits for native contacts, and removes its fixtures in
`finally`. Pass its absolute path to the engine's `run_csharp` tool (copy it
to the tool's exchange directory when required).

Checks cover player-only collision filtering against world/enemy/loot shapes
and custom-tagged triggers, preserved ordinary trigger/solid defaults,
spawn-inside and multiple child colliders, full-health/counter
eligibility changes without reentry, single grants with overlapping players,
line of sight, magnet movement, component cleanup, expiration and weapons.
The outside-32-unit case invokes the production contact method synchronously
after establishing a real overlap, before the next magnet step can move the
pickup inside range. These checks do not prove remote-client replication,
host migration or paused-round behavior; verify those separately in native
multiplayer. Compiling this script or inspecting source is not a native pass.

### Central loot catalog

`GameLootCatalog.All` defines every loot item in one typed table: its stable
`LootKind` ID, display name, effect and amount, explicit `CanBeMagnetAttracted`
boolean, rarity bucket, collection callbacks, weapon resource binding, and visual model parts.
The existing procedural prototype models are represented as named parts with
model paths, positions, dimensions and tints; the die's pip layout is generated
once by the catalog. All prototype geometry builders are grouped at the bottom of
the catalog, keeping the item table short. Pickups render these same parts on each client.

Crates use `GameLootCatalog.Roll`: the contextual revive-flare roll comes first,
then a rarity bucket is drawn using `GameLootCatalog.Rarities`, then an item is
drawn uniformly from that bucket. Configured chances are **Common 40%, Uncommon
30%, Rare 15%, Epic 10%, Legendary 5%**. Health is Common; armor and reroll dice
are Uncommon; frag and sticky grenades (two per pickup) and sentry kits are Rare. The supply
pool excludes weapons and contextual flares. Epic and Legendary currently have no
supply items, so they are excluded before drawing and the populated weights
normalize to 40:30:15. This follows modifier
draws' empty-bucket policy without changing the shared `RarityDraw` algorithm.
There is no retry, lost item, or invented reward for an empty tier.
Configured chances must total 100%, with at least one populated positive-chance
supply bucket. Zero-chance buckets are disabled. Adding an item to a populated
bucket changes odds within it; populating a previously empty tier changes the
normalization and requires revisiting effective rates. These rates apply after a
failed flare roll. Flare eligibility and its time-dependent chance remain in
`GameCrateSpawner` so dead-player counts, flares already in play, and existing
scene tuning keep working. The flare is the one-off pre-roll outside the rarity
buckets (its `Rarity` is unset); normal items only specify their rarity and need
no per-item drop-rule setting. Rifle/shotgun `WeaponSlot` bindings retain the
spawner's custom weapon overrides; resource paths supply defaults.

For [Trello 145](https://trello.com/c/vpnKwEyD/145-increase-drop-rate-of-armor),
the review requests the five-tier table above and moves armor/dice into the same
Uncommon pool, preserving equal chances for those two items. No higher-tier
rewards were specified; empty-tier exclusion deliberately avoids adding weapons
to supply crates or inventing new rewards. **Configured percentages are not
effective draw percentages until every tier is populated.** With that change's
pool, health receives 4/7 (57.142857%) and armor/dice each receive 3/14
(21.428571%) before flares. This supersedes the earlier one-third-each tuning.
Compared with the original main baseline, armor increases from 10%, dice
decreases from 45%, and health increases from 45%. Armor still grants five points;
modifier/event rarity tables and weapon-only crates remain unchanged.

Grenades and sentry kits have since filled the Rare tier, so the table below is historical. Before
flares, health now receives 8/17 (47.1%), armor and dice 3/17 (17.6%) each, and frag
grenades, sticky grenades and sentry kits 1/17 (5.9%) each.

| Per-item result | Before, no flare | After, no flare | Before, 25% flare | After, 25% flare |
| --- | ---: | ---: | ---: | ---: |
| Armor | 10% | 21.428571% (3/14) | 7.5% | 16.071429% (9/56) |
| Health | 45% | 57.142857% (4/7) | 33.75% | 42.857143% (3/7) |
| Reroll dice | 45% | 21.428571% (3/14) | 33.75% | 16.071429% (9/56) |
| Revive flare | 0% | 0% | 25% | 25% |
| Rifle / shotgun / baseball bat | 0% | 0% | 0% | 0% |

For any contextual flare chance `f`, armor and dice each receive
`(1 - f) * 3 / 17`, each Rare item `(1 - f) / 17`, and health `(1 - f) * 8 / 17`.
These are per-item rates, not
the probability of at least one armor pickup in a multi-item crate. Supply crates
still roll 1-3 items by default, plus their unchanged XP orbs. Weapon crates use
the separate `RollWeapon` pool (one third each for rifle, shotgun and baseball bat, no armor or flares).
Normal enemies drop XP only; explicit dropship reward counts and debug-spawned
armor bypass the random supply draw and remain unchanged. Armor from every source
stops at the player's armor cap; ineligible pickups are not rerolled into other items.
Deterministic tests enumerate roll midpoints and check adjacent floating-point
boundaries, flare priority, weapon exclusion and unchanged collection capacity.

Both crates and debug commands explicitly resolve a catalog definition and pass
it to `GameLootPickup.Spawn(groundPosition: ..., definition: ...)`. There is no
per-call magnet default or inferred weapon policy. Collection and attraction use
the entry's `CanCollect` callback; successful contact invokes its `Collect`
callback with the configured amount. `ILootCollector` exposes the player
capabilities those callbacks need, keeping catalog rules testable without the
engine. `GamePlayer` implements the contract using its existing health, armor,
dice and revive-flare operations. Pickups retain host, round-state, range and
line-of-sight checks and only disappear after successful effect application.
Each armor pickup grants 5 armor points and is displayed as `Armor +5`.
Collecting an item shows short text above the player, such as `+5 Armor` or `+1 Reroll`.
Only the player who collected it sees it. It shows what was really gained, after
bonuses and caps, and items collected together stack as separate lines. Weapons
have no text because the pickup prompt already names them. New consumables need a
`PopupLabel`, plus `GetHeld` if they have an amount.
The display name for weapons still comes from
their actual weapon resource. To add an item using an existing effect, append a
stable ID to `LootKind` and add a catalog entry with its settings and visual parts.
New behavior is registered through the entry's eligibility/application callbacks
rather than a pickup-component effect switch.
Modifier offers use their own rarity catalog and the runtime empty-bucket
handling described above; loot probabilities and flare handling are unchanged.

The HUD always shows the local player's remaining Reroll Dice. While choosing an
upgrade, click the reroll button or press R (`RerollModifiers` input action) to spend
one die. Rerolling preserves the pending choice count, owned upgrades and More Choices
slot count (up to eight, limited by the eligible pool), draws
distinct eligible modifiers and changes at least one card, rather than only changing
their order. If a draw repeats the old set, one card is replaced by a rarity-first
eligible alternative outside the old offer. The button is disabled with no dice, while dead/round-over,
or if the current offer already contains every eligible modifier; no die is spent in those cases.
The host validates the offer ID, ownership, round state and balance; a successful
reroll invalidates the previous offer so duplicate requests cannot spend another die
or select an old card. New rounds start with zero dice.
Each successful reroll increments the player's round stat `times_rerolled`, shown
as "Times rerolled" in the scorecard's Upgrades section. Like other upgrade rows,
it is hidden if every player has zero. Rejected requests and dice pickups do not count.

## Bullet and effect behavior

- Player bullets exclude the shared player physics-shape tag during both muzzle
  clearance and travel, without scanning players for each shot or sweep. Each player
  tags its controller shapes at startup, including child colliders and late joiners.
  Teammates do not take damage or consume
  piercing targets. World geometry, enemies, supply crates and dropships still block
  player shots normally. Enemy bullets still pass through enemies and hit players.
- The host chooses one unlocked effect type by its `DrawWeight`, then rolls that
  type's application chance. Failure remains a physical bullet; no other effect
  gets a second chance. With fire alone, this is exactly the displayed fire chance.
- A fire bullet is orange-red on every client. Normal player bullets stay yellow;
  enemy bullets stay magenta. All bullets retain their existing physical impact
  damage. Fire adds timed damage only to surviving enemies, not players or crates.
- Bosses take damage and show hit feedback without interrupting movement, punch
  windup, or their charged stun attack. Their zero `HitStaggerDuration` disables
  gameplay stagger; regular enemies retain their configured hit stagger.
- Burning enemies are wrapped in flickering orange flames around a bright yellow core,
  from their feet to above their head. More fire stacks make the flames larger.
  `BurningVisual` builds these locally from the synchronized fire stack count, so
  bullet ignition and spread use the same visual on every client. The flames follow
  the enemy, disappear when fire expires or the enemy dies, and are cleaned up on
  disable. They have no collision and do not alter blood or hit-flash materials.
- Each projectile snapshots its effect settings when fired. Later upgrades affect
  future bullets, not in-flight bullets or already burning enemies.
- Each application has independent expiry and attacker credit. Two stacks deal
  twice the per-stack DPS while both are alive. A 10-second application followed
  five seconds later by another leaves five seconds on the first and ten on the
  second. Applying at cap replaces only the oldest application.
- The cap is shared per damage type on the target, using the incoming application's
  cap to decide whether another stack can be added. A lower-cap player's bullet
  renews the oldest stack without deleting another player's other stacks.
- Damage uses one-second ticks, paying partial intervals on expiry or reapplication
  rather than causing continuous hit-stagger every frame. It integrates elapsed time and never
  continues beyond expiry. Death, disable and round end clear effects. Invulnerability
  consumes elapsed effect time without applying damage.
- Fire ticks use `GameEntity.TakeDamage`, so they respect the existing armor rules:
  each application's damage tick spends `FireArmorCost`, with partial protection
  controlled by `ArmorDamageOverflow`. Physical bullet impact spends physical armor
  separately; a surviving enemy can still ignite after armor blocks that impact.
- Once per second and on death, each burning enemy rolls spread once per effect type, using
  its newest spread-enabled application's settings and original attacker. On
  success, one randomly selected living, damageable enemy within range and line of
  sight receives a fresh application. Already burning enemies qualify only below
  the incoming stack cap; spread never refreshes a full target. Spread cannot hit
  players or crates. Spread can propagate again from newly infected enemies.
- Fire damage and kills use the existing per-type player statistics. Stack counts
  and acquired modifiers are host-synchronized; inventory icons expose upgrade
  descriptions on hover.

## Enemy architecture

Enemy code lives in `Code/game/enemies`, including spawning, aggro and ragdoll
collision helpers. `GameEnemy` is the concrete default melee enemy and the shared
base for `GameEnemyRanged`, `GameEnemyExploding` and `GameEnemyBoss`. Each spawned
object has one enemy component, not a base component plus variant components.
Existing `GameEnemy` prefab references remain valid.

The base owns descent, target selection, aggro, slowing, hit reactions, crowd
spacing, melee combat and ordinary XP/ragdoll death. On death every peer replaces the
animated body with its own un-networked ragdoll, launched by the synchronized
`DeathVelocity` and removed with the enemy after four seconds. Ragdolls collide with
the world but not with characters or each other. Enemy models therefore need a
`PhysicsShapeList` and `PhysicsJointList` in their `.vmdl`; re-exporting a model with
renamed bones or a different scale means updating both lists. Joint friction torque is
baked at the authored model size, so models exported at a large scale (the boss and
exploding enemies) need a far smaller `friction` or their joints lock. Variants override
`UpdateCombat`, `CancelAttack`, `ConfigureCorpse` or `OnHealthDepleted` as needed.
Ranged enemies own their projectile charge and wandering; exploders attach the
shared explosion effect to their corpse; bosses add their stun attack and end
the match without dropping XP. `Kind` is polymorphic, so
damage and kill statistics still see every variant through `GameEnemy`.

After each shot a ranged enemy strafes away from the side of its target where other
ranged enemies are most crowded (`RangedEnemySpacing`), so a group fans out around
the player. Shot intervals vary by 25% either way so groups do not fire in volleys.

The replacement models play idle and movement clips through
`CharacterLocomotion`. In gameplay, the player's neutral pistol-aim clip is
layered over the upper body while any gun is equipped; the lobby and enemies
continue using their existing sequence-based locomotion. Enemy attacks play
full-body clips once, then return to idle or movement: basic and boss enemies
punch, and exploding enemies bite, when their melee lunge starts; ranged enemies
headbutt when releasing a projectile, and bosses also punch at stun impact.
Existing damage, projectile,
charge and recovery timings are unchanged. Stagger/cancel interrupts attack poses.
Dead enemies immediately stop moving and colliding, collapse into a ragdoll, and
are removed after four seconds. Exploding enemies instead remain until their
existing fuse and blast visual finish, and are not launched, so the body stays near
the blast. The host owns cleanup and damage, while each client starts its own
ragdoll from the synchronized health state. Bosses end the round immediately and
ragdoll without dropping XP. Player shooting, player death and character
hit-reaction animations are not yet connected.
Gameplay blends the eight directional movement clips continuously using smoothed
velocity relative to cursor-facing; cursor aim and firing remain immediate.
The imported AnimGraph2 clips have a different root orientation from the
ModelDoc sequences. Gameplay applies a graph-specific player orientation offset
to the renderer and directional locomotion; the lobby retains the sequence offset.
The held weapon also corrects the imported hand's orientation. Aim and shot
directions remain in world space.
Their ModelDoc mesh import scale must remain 1, with the size adjustment on the
prefab's renderer object, so the mesh and animated skeleton scale together.
The ModelDoc take indices refer to the current FBX export order; recheck them
against the source clips whenever an FBX is re-exported.
The player Blender source and FBX retain only 14 actions: T-pose, Death01,
Hit_Chest, idle, eight directional jogs, pistol aim and pistol shoot.
Their FBX take order is T-pose (0), death (1), hit (2), idle (3),
back-left/back/back-right (4/5/6), forward-left/forward/forward-right (7/8/9),
left/right (10/11), aim (12) and shoot (13). Both the ModelDoc sequences and
the separate AnimGraph2 `.anim` assets must use these indices.
The Blender source uses lossless file compression; retained animation curves,
mesh, UVs, skin weights and the rig are unchanged.
Boss and exploding prefabs use their own `model_enemy_boss.vmdl` and
`model_enemy_exploding.vmdl`, with both model path and asset GUID updated.
The boss maps attack/hit/death/idle/move to Punch/HitReact/Death/Idle/Walk
(takes 8/2/0/3/10); the exploding blob maps them to
Bite_Front/HitRecieve/Death/Idle/Walk (takes 0/3/2/4/7).
Their body materials use the textures under `Assets/textures`, matching the FBX
texture references; the similarly named textures beside the FBXs are different
images and are not used. The boss reuses the white teeth material for its white
belly and has its own pink tongue material. Renderer scales of 0.16685345 (boss)
and 0.30068141 (exploding) preserve the previous models' idle heights; root scale,
colliders, combat timings and tuning are unchanged. These FBXs import into s&box
at 100 times Blender's normalized dimensions. Determine renderer scale from
compiled engine measurements, not Blender-imported bounds alone; keep ModelDoc
mesh import scale at 1 so mesh and animated skeleton remain aligned.
The shapes and widths differ.
The player has a `hold_R` weapon attachment, although its placement still needs
visual verification.

The gameplay spawner references four editor-authored prefabs in `Assets/prefabs`:
`game_enemy.prefab` (melee), `game_enemy_ranged.prefab`,
`game_enemy_exploding.prefab` and `game_enemy_boss.prefab`. Each prefab has exactly
one enemy component: the base for melee, or the appropriate subclass for a variant.
Edit inherited health, movement, melee and XP settings on that component, alongside
the subclass's projectile, explosion or stun settings. Edit the prefab hierarchy
for models, clothing, colliders and scale; the boss prefab owns its 1.8 scale,
3000 health, 25 punch damage and reduced hit-reaction strength.

The spawner selects a prefab using the existing exploder-first probability rules,
then clones it disabled, applies deployment settings, enables it and network-spawns
it. It preserves the authored scale and rotation and never adds or replaces enemy
components. Missing selected prefabs are reported rather than silently spawning a
different type. Boss spawning uses `BossPrefab`. Reinforcements with an explicit
prefab use it unchanged; reinforcements without one use the same random selection
as ordinary spawns and skip the aerial descent.

To add a variant, derive from `GameEnemy`, override only the relevant hooks and
call the base lifecycle methods when overriding startup, updates or disabling.
Author a prefab with that subclass as its only enemy component, and assign it to
the appropriate spawner slot. Reinforcements accept custom enemy prefabs without
changes to the common lifecycle. Do not add a separate `GameEnemy` alongside a
subclass: the subclass already provides the base behavior and inspector properties.

## Adding another type

Runtime combat types follow the upstream `Game*` naming (`GameEntity`, `GameEnemy`,
`GamePlayer`, `GameModifier`, `GameDamageType`). Modifier UI lives in
`GameModifierPicker` and `GameModifierInventory`; the test project links the renamed
catalog and damage-type source files.

For another timed effect, add its unlock/spread/upgrade modifier definitions and
prerequisites, then add a `DamageEffectDefinition`. Shared rolling, stack lifetimes,
damage attribution and spread logic do not need type-specific branches.
New effect upgrades use the generic synchronized modifier dictionary.
`GameEntity` separates ticking, spread rolls, target eligibility and line-of-sight checks
into helpers. Its round-manager property caches the scene lookup while the manager
is valid and reacquires it after removal or a scene change.

Instant effects use `InstantDamage`, with zero duration/DPS and no timed spread.
Chain settings are optional: omitted numeric properties default to zero and disable
chaining. A non-chaining instant effect may omit its chain radius; enabled chaining
requires a positive radius. Nullable chain fields are not needed.
`GameEnemy.ApplyDamageEffect` is the public entry point, so projectile impacts select
an enemy before applying an effect; players and crates do not expose that method.
`DamageEffectChain` selects each next target before dealing damage, then rechecks
eligibility before hitting it. This supports lethal hits without chaining through a
new ragdoll. Explosion settings dispatch to `GameExplosionEffect` for the delayed
area blast rather than entering either the chain or timed-stack implementation.
Stuns likewise need an explicit implementation.

## Validation

The deterministic test executable links the production catalog, chain and stack logic and
uses the installed engine's real `Color` type, without starting an editor or adding
NuGet packages:

```powershell
dotnet run --project .\Tests\DamageFramework.Tests.csproj -p:EngineDirectory="$env:FACEPUNCH_ENGINE"
```

To run only the projectile collision regressions, append `-- --filter projectile`.
The case-insensitive name filter runs matching tests and rejects an empty selection.
These source-contract checks cover the shared muzzle/travel trace, player physics-shape
tag assignment and filtering without player enumeration, unchanged enemy-shot filtering,
blocking targets and piercing rules. They do not execute native physics.

If the shell does not have the engine variable, use
`[Environment]::GetEnvironmentVariable('FACEPUNCH_ENGINE', 'User')` or pass your install
directory explicitly. Tests cover prerequisite gating, exact rarity boundaries and
uniform within-bucket draws, shared rarity names and independent probability tables,
random-call counts, empty-bucket renormalization (including reroll replacements),
catalog effect callbacks, invalid IDs/rolls, offer uniqueness, More Choices ranks
and caps, small eligible pools, rare-modifier offer frequency,
proc thresholds, mixed fire/shock draws without retries, shock progression, per-hop
chance thresholds, unique targets, exact chain limits, post-hit eligibility,
independent expiries, exact damage, stack replacement, spread capacity, source
attribution and cleanup, explosion defaults, serialized enemy warning timing,
bullet-pool exclusion, and rejection of mixed explosion/stack/chain settings.
Explosion source-contract checks also protect immediate death arming,
host-only/single-blast guards, round-end cancellation ordering and corpse cleanup.
These structural checks do not replace live network/rendering verification.
Use `-- --filter explosion` after the test runner command to run these checks alone.
Enemy prefab checks also verify one correctly typed enemy component per prefab,
local controller references, health/XP/scale tuning and all four gameplay spawner
references.

For gameplay verification, open this worktree's `.sbproj` in s&box, pick Fire Rounds,
then test fire bullets against enemies and crates. Burning enemies should display
the moving orange/yellow wisps, which disappear after the last fire stack expires.
Pick Shock Rounds to check blue bullets and brief cyan arcs. With Conductivity
maxed, the base shock must hit at most two enemies; each Chain Reaction pick adds
one target and 60 units of range per hop. Check walls, range, armor, lethal hops, round end, original-player electric
damage credit, and that shocks never leave timed stacks or lingering arc objects.
Kill an exploding enemy to verify its 1.5-second corpse warning and single blast,
including while its ragdoll is still moving:
nearby enemies and players take 40 explosive damage, targets beyond 100 units
or behind walls remain unharmed, and five armor blocks the hit. Check that the
corpse disappears after the 0.4-second blast visual and that round end cancels
pending explosions without damage.
Pick Layered Flames and Spreading
Flames to verify stacking and spread; Wildfire must not appear before spread is owned.
The editor validates networking and rendering as well as the C# compile.
Pick More Choices through all five ranks: future offers should grow from three to
eight cards when enough upgrades are unlocked. Verify keys 4-8, mouse selection,
controller selection (LB/RB or D-pad and A, with X to reroll),
wrapped card rows, queued picks, and a remote player's synchronized offer. With fire
locked, verify the picker shows fewer cards rather than duplicates.

With two players, fire through a teammate (including their child colliders) toward
an enemy, crate, dropship and wall. Repeat with the teammate overlapping the muzzle,
entering an in-flight shot's path, dead or invulnerable, and with piercing enabled.
Player shots should pass through without damage or spending a pierce, then hit the
normal blocking target. Check that enemy shots still pass through enemies and hit
players, and that walls stop them.

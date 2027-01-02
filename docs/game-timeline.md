# Game timeline

The HUD shows a 780-pixel-wide rolling two-minute window: 18 seconds of history
to the left and 102 seconds of upcoming events to the right. **NOW** stays 15%
from the left edge, reserving most of the timeline for the future;
event icons move left as the host-synchronized round clock advances. Events
dim once their timestamp has passed and leave the view after another 18 seconds.
Time labels show total elapsed minutes and seconds, without a fixed endpoint.

When the boss is defeated or every player dies, the end scoreboard displays
**Time Taken** beneath **Round Complete** on both the Timeline and Summary tabs.
It uses the host-synchronized final round duration in `minutes:seconds` (for
example, `5:07`), measured from round start, including time spent fighting the
boss. The duration stays frozen while the scoreboard is open.

Events beyond the right edge appear as smaller pipeline icons. Their tiny
`min` labels round up the time until they enter the visible window, **not**
the time until they occur. For example, a boss due at 5:00 starts in the
pipeline with `4 min` and enters the view at 3:18.

The round clock, schedule, recorded moments, and end state are synchronized by
`GameRoundState`, a network-spawned child the host creates at round start. Do not
add `[Sync]` properties to `GameManager`: the scene-authored manager is
snapshot-only, so clients never receive later changes to them.

When the host leaves cleanly, the engine makes a client the new host. Its
`GameManager` rebuilds the host-only schedule and event actions, then resumes from
`GameRoundState.SlotRollSeconds` and `WeatherSlotRollSeconds`, so past events and
consumed rolls do not repeat in either schedule.
The boss passes to the new host; regular enemies are destroyed and respawn at the
normal rate. If the host crashes, the engine ends the session for everyone.

`GamePlayerStats` syncs graph history during the round so a new host can continue
it. Moments and levels sync as they happen; combat buckets sync once per second,
and the new host fills any unpublished remainder from the synced totals. The other
clients rejoin the new host with new players, so each peer keeps departed players in
`GameRoundState.DepartedPlayers` and `DepartedStats`, and the host restores them by
Steam ID. The same applies to anyone who drops and rejoins during the round. Level,
upgrades, weapon, health, armor and stats come back, and dead players stay dead.
Position and active effects such as burning or stun do not. A player who left alive
counts as alive for 15 seconds, so the round does not end while they reconnect to a
new host whose own player is dead. When adding synced state to `GamePlayer`, add it
to `GamePlayerRecord` too.

`GameManager.TimelineEvents` reads all events, including the boss, from replicated
world-event schedules. Events use their scheduled time until they
successfully spawn, then their actual arrival time. Failed spawns retry once
per second and do not record a successful occurrence.

## Player upgrade progression

A fresh round starts players at level 1 with no pending modifier choice or offer.
The first choice is earned by reaching level 2 through XP, not by spawning.
Each subsequent level-up queues one choice; XP crossing multiple thresholds keeps
all earned choices and any leftover XP. Normal offer sizes, rerolls, controller
navigation, pause behavior and host-authoritative selection remain unchanged.
Rejoining the same round restores saved XP, level, upgrades and outstanding
choices without adding or discarding a choice. Starting a new game loads a fresh
scene and round state rather than carrying those records into the next round.

Run `Tests/Native/ProgressionChecks.cs` through the native editor's `run_csharp`
tool in an isolated, fresh playing host round. It checks actual prefab startup,
the first XP threshold, multiple level-ups, stale selection rejection, departure
and owner restoration with both pending and consumed choices, and re-enabling.
It also starts a new game and checks the fresh round and player state.
This exercises component restoration locally, not a second client's transport.

## World events

For implementation steps and validation requirements, see
[Adding a world event](event-authoring.md).

`GameEventSchedule` controls random frequency through `GameEventSlot` definitions
and guaranteed arrivals through `GameFixedEvent` definitions.
`GameEventCatalog` only defines event types,
their rarities, icons, labels, and start callbacks, like the loot/modifier catalogs.
The framework lives in `Code/game/events/`. `GameManager` dispatches catalog
callbacks through the common `IGameEventAction` interface; event implementations
are registered by `GameEventActions`, not hard-coded into the manager.
`GameDropshipEvent` owns the dropship configuration and spawn logic, while
`GameDropship` handles the ship's lifecycle. `GameWeaponAirdropEvent` owns weapon
delivery placement and starts `GameWeaponAirdrop` through the same action registry.
`GameBossEvent` spawns the match boss using the existing enemy spawner and records
its replicated identity on `GameRoundState`. The manager has no event-specific schedule, spawn
branch, or retry clock. Defeating that registered boss still ends the match.
`GameFog` starts weather through that same registry and synchronizes its clock
while ramping the scene's native height fog above its persistent baseline.
`GameRescueSurvivorEvent` places a stranded human who becomes an armed formation
companion after a nearby **Use** interaction. Multiple events can add companions;
survivability is configured on the event component. See
[survivor rescue defaults](event-authoring.md#survivor-rescue-defaults).
`GameEventCatalog.AllEvents` exposes
the catalog's definitions.
Every random slot draws a rarity using the shared `RarityDraw`, then an equally likely
event in that rarity. Slots have independent timing and rarity weights, so an
early slot can use different rarities from a later or recurring slot.

Gameplay configuration lives in `GameEventSchedule.DefaultSlots`; weather uses
`DefaultWeatherSlots` and a separate scheduler instance:

| Slot | First roll | Event delay after roll | Repeat behavior | Rarity weights |
| --- | --- | --- | --- | --- |
| Gameplay events | Round start | 90–180 seconds | Roll again at the sampled timestamp | Common 57.5%, Uncommon 30%, Rare 12.5% |
| Weather | Round start | 90–180 seconds | Roll again at the sampled timestamp | Common 100% |

The first opportunity is 1.5–3 minutes into the round. Each following opportunity
is a fresh uniform 90–180 seconds after the previous planned opportunity,
including quiet and reserved outcomes. This avoids independent window offsets
that could bunch normal arrivals together. Quiet outcomes, boss reservations,
and failed-start retries can still make actual event gaps differ from that range.

Gameplay Common contains only an explicit quiet interval (no event); Uncommon
contains the weapon airdrop, and Rare contains the alien dropship and survivor
rescue. Each gameplay opportunity has a 57.5% quiet chance, a 6.25% dropship chance,
a 6.25% rescue chance, and a 30% weapon airdrop chance.
Removing fog does not change the combined gameplay rarity weights or
cadence. Weather Common independently selects quiet, thick fog, rain, wind, snow,
or overcast equally.
`GameEventDefinition.IsWeather` selects the pool; adding weather never dilutes
gameplay rarities. Only `None`, the quiet outcome, is shared.
These are draw probabilities before reserved-time filtering; conflicting arrivals
are skipped. Random events are not guaranteed. Quiet is a real Common catalog choice, not an empty
rarity. Weapon airdrops no longer have separate fixed arrivals at 1:00, 5:00,
10:00, etc.; they use the same slot delays and rarity draws as dropships.
Rarities without event definitions are excluded and their weight is redistributed
proportionally among populated, enabled rarities. This does not retry random rolls.
A configuration with no populated positive-weight rarity is rejected explicitly.
New random-eligible event types can populate those rarities without changing
the scheduler. The boss has Legendary metadata but is fixed-only
(`RandomEligible = false`), so it never changes random rarity populations.

Configure each slot's `FirstRollSeconds`, `MinimumDelaySeconds`,
`MaximumDelaySeconds`, `RepeatIntervalSeconds`, `RepeatAfterDelay`, and `Rarities`
in `DefaultSlots`, or supply a custom slot list to the scheduler constructor.
`RepeatAfterDelay` repeats at the sampled arrival timestamp and also samples a
delay for quiet outcomes. It requires a positive minimum delay and a zero fixed
repeat interval. Without that mode, a positive repeat interval uses a fixed
cadence and zero makes a slot one-shot; quiet outcomes in those modes do not
consume timestamp rolls. An empty slot list disables random events. The scheduler snapshots
configuration so later list mutations do not alter an active round.
Default definitions are rebuilt from current code and the host creates a new
scheduler at round start. This avoids s&box hotload preserving obsolete static
slot settings or editor-created scheduler state. Start a new round after
changing slot tuning; an already-running round retains its snapshot.

`GameEventSchedule.DefaultFixedEvents` guarantees one boss at **5:00**, using
`StartAtSeconds = 300` (total elapsed round seconds, not a relative delay).
Its reservation includes **4:30 through 5:30**, using configurable 30-second
padding before and after the timestamp. Padding defaults to zero for new fixed
definitions, which reserves just their exact timestamp. Fixed entries appear on
the timeline at round start without consuming random rolls. Random arrivals
inside a lock are skipped without rerolling or changing the next slot boundary.
Overdue random gameplay events cannot start or retry inside a gameplay lock;
they resume afterward. The boss lock does not suppress weather.
Fixed events have independent one-second retries, so failed random starts cannot
delay the boss's initial attempt. Locks stay at their planned times on failure.
Already active ships/deliveries and normal enemy spawns continue; a reservation
does not enforce exclusive event lifetimes. Overlapping fixed locks are rejected.
Supply custom `fixedEvents` to the constructor to override the guaranteed list;
empty `slots` and `fixedEvents` together disable the entire schedule.

Weather has one active capacity, independent of any ships or deliveries. Busy
weather retries do not delay gameplay starts, and gameplay cleanup never clears
weather. Weather controllers retain their replicated active flag and age for
late joins, expiry, round-end cleanup, and scene restarts. A hotload into an old
round starts the new weather cadence at the current time without replaying it;
the existing gameplay schedule remains intact.

A selected event is scheduled uniformly within its slot's delay window and
immediately appears on the timeline/pipeline. Multiple ships may remain alive.
Frame skips process missed slots chronologically without rerolling consumed
windows. All clients share the host's schedule; clients never roll their own.

### Thick fog weather

Thick fog is selected only through the normal Common random slots; there is no
guaranteed weather arrival. Ambient mist remains present independently of events.

Thick fog is a Common visibility event, not a damage or stat modifier. It lasts
**60 seconds total**: **20 seconds fading in**, 20 seconds at full density, then
**20 seconds fading out**. Its timeline entry uses the `foggy` icon. Successful
arrival records "Thick fog rolled in"; natural expiry records "Thick fog cleared".
Round end cancels thick weather and restores ambient fog without recording natural expiry.

The scene contains **one built-in `Fog` component**, referenced by
`GameFog` on the round manager. Its world-height gradient and color are authored
in the editor. It stays at a subtle **0.04 baseline opacity**, including between
rounds. The event ramps maximum height opacity up to **0.75**, holds, and fades
back to baseline. These opacities are inspector properties on `GameFog`; keep the
fog's authored `HeightColor` alpha equal to `BaselineOpacity` for the same ambient
editor preview. The gradient starts eight units above the fog object and fades
over 320 units. Distance fog and sky effects are disabled, so coverage does not
depend on distance from the camera or arena center.

The host synchronizes the active flag and event clock on the existing manager.
Each peer derives the same opacity from event age, including late joiners.
Overlapping occurrences wait through the shared scheduler's retry path instead
of stacking effects or restarting the clock. Disabling the controller or ending
the round restores baseline fog. The fog component is not destroyed or recreated.

This deliberately uses native height fog rather than custom rolling-cloud
shaders, translucent strata, or dozens of generated banks. It does not follow
the player or camera. It has no dependency on volumetric-fog graphics settings,
custom shaders, or camera overrides. This is a height gradient, not true
volumetric scattering or bespoke drifting cloud banks.

Dropships descend for three seconds onto clear, flat ground, then become
shootable. A landed ship deploys one enemy every three seconds from a nearby
ground-level exit, in addition to normal spawns. It persists until destroyed.
Alive players get a green arrow and health/distance label for the nearest ship,
pinned to the edge when off-screen. Dead players retain the red revive-flare
arrow instead. Destruction stops reinforcements, removes the arrow (or retargets
another ship), records a world moment, and drops **100 XP total**, **one health
kit**, and **one armor kit**. XP is spread across at most four larger orbs
(four 25-XP orbs by default), using the shared value-based colors, scaling,
and merging behavior from `GameExperienceOrb`. XP is not awarded to every player
separately. Kits use the existing loot catalog effects.
No reward is granted for cleanup or round end.

The `GameDropshipEvent` component configures health (default 500), deployment
interval, landing radius, and XP (0–1000). The runtime action registry adds it
to the manager object when a round starts, or it can be added beforehand in
the editor to customize settings. Its typed `LootDrops` list is configured in
code and accepts any `LootKind`, with inclusive minimum/maximum counts from
0–20 per entry. Equal bounds give a fixed count; zero bounds disable that drop.
For example, `new GameLootDrop(LootKind.Armor, 1, 3)` drops one to three armor
pickups. The ship snapshots the table on arrival, and rolls each entry once on
destruction. Adding loot never requires a new per-item property or spawn branch.
An optional enemy prefab
supports future heavy reinforcements; unset uses current randomized enemy
variants. Custom prefabs retain their authored variants. No heavy enemy type
is introduced yet. Ship visuals are an assembled prototype using existing
development models.

Objective UI lives in `Code/game/markers/`. `GameDropshipMarker`,
`GameReviveFlareMarker`, and `GameWeaponCrateMarkers` select targets and supply presentation data to the shared
`GameObjectiveMarker`. The shared component only projects a world position,
clamps the arrow to screen edges, and renders the supplied label, icon, and
color; it contains no target-type branches. Weapon pointers use a tighter
vertical edge inset to stay clear of the lower HUD. Existing marker types retain
their default inset.

Arrival, landing, and destruction are recorded as actual round-results moments.
Scheduled events after round end do not execute. There are no recurring bosses.
Defeating the boss still ends the match; the clock freezes at round end.
Change the boss timestamp and padding in `DefaultFixedEvents` for different
round tuning; the manager no longer has a separate countdown setting.
`ShouldEndWhenAllDead` is enabled by default and in the game scene: a solo
death or a full-team wipe opens the round results. A teammate dying while
another player is alive still allows revives. Disable this setting in the
GameManager inspector only when debugging revives.
The boss health/status display and stunned-player indicator remain below
the timeline.

## Weapon airdrops and crates

A host-spawned aircraft flies over clear ground selected by the crate spawner,
releases cargo after three seconds, and delivers a blue-and-gold weapon crate
after five seconds. The aircraft leaves after six seconds. Clear-ground selection
avoids players, existing crates, and other incoming deliveries. Failed placement
or spawning is logged and retried; no event is recorded as successful before it
actually happens. Inbound deliveries stop when the round ends.

Weapon crates have 30 health and drop **1–3 weapons**, each independently and
equally chosen from the rifle, shotgun and baseball bat, plus **0–3 XP orbs**. Repeats are
possible. They never drop consumables or revive flares, and do not consume regular
crate respawn slots. Regular supply crates now exclude weapons: after the
unchanged contextual flare roll, Common contains health and Uncommon contains
armor/dice equally likely. Rare contains frag grenades, sticky grenades and sentry kits,
equally likely. Configured rarity weights are 40/30/15/10/5; currently
empty Epic/Legendary supply tiers are excluded, normalizing populated weights
to 40:30:15. Thus health receives 8/17, armor/dice each receive 3/17, and each Rare item receives 1/17
without flares, plus unchanged XP orbs; see the
[loot tuning table](damage-effects.md#central-loot-catalog) for effective rates
when the contextual flare roll is enabled.

Living players see a gold **Weapon crate** arrow and distance for each landed,
unopened crate. Like the revive-flare pointer, it hovers above visible targets or
pins to the screen edge for off-screen targets. Breaking the crate removes its
pointer. Dead players retain their existing nearest-flare pointer.
Actual airdrop launches and crate landings are recorded as world moments in the
round results. Launches use the catalog's generic arrival moment; landing remains
part of the weapon delivery lifecycle.

The boss is due at five minutes. Airdrops only occur if the match lasts long
enough and their selected timestamps are outside the boss's reservation.

## Round results

The results screen opens on **Timeline**; **Summary** preserves the scorecard.
Basic mode exposes **Damage dealt**, **Enemies killed**, and **Level**, with
damage selected initially. Choose one stat family at a time; switching families
replaces the previous selection and resets its breakdown. **Advanced** exposes
the remaining combat and survival totals; upgrade counts and rerolls are only
shown in the Summary scorecard, not offered as chart metrics. Empty optional
rows stay hidden. Returning to Basic keeps the selected advanced stat's button visible.
Player buttons toggle all lines and moments belonging to that player.

Each view has exactly one labeled raw-value axis, shared across visible players.
Axis tick labels round to the nearest whole number; underlying values, graph
scaling, legend totals, and line-point tooltips retain their precision.
The legend identifies each player's total line by color and shows its final value.
Kills can show a stacked **By enemy type** breakdown. Damage dealt can show
**By enemy type** or **By damage type**; these are alternatives, not combined,
because they each partition the same total. Damage taken supports **By damage
type**. Boss damage is already included in the enemy-type stack, not added again.
Bars show cumulative category totals, not activity within an interval, so they
use the same scale as the total line. At each snapshot, player stacks appear
side by side; category colors are shared across players, and outlines match
player line colors. Segment tooltips show only `Player - Category - Amount`,
with the amount rounded to the nearest whole number. Up to twelve evenly spaced bucket-end snapshots
(including the final endpoint) keep bars readable on long rounds; total lines
retain every 15-second point. Hiding all players shows an explicit empty-state
message; key-moment filters remain independent.
Time labels are elapsed round time, not wall-clock time.

Level starts at one and changes in steps at the exact host-clock time of each
level-up, including multiple levels earned simultaneously. These sparse level
changes are replicated with the frozen round results, not combat-bucketed.
Level-ups and modifier consumption remain separate: choosing an upgrade later
does not move the level-up time or the upgrade icon.

The host aggregates each stat as it is recorded into sparse, half-open 15-second
buckets (`[0,15)`, `[15,30)`, etc.). No raw combat event list is retained.
Stat storage is O(players * active stats * duration / 15), with O(1) updates per stat
event, plus O(milestones) for the much rarer timestamped moments.
At round end, the host publishes frozen bucket deltas and exact
milestone timestamps through replicated collections. Clients build only the
selected stats' cumulative series, carry totals across quiet buckets, and
include the final partial bucket. A bucket's total is plotted at its end;
lines between points do not imply exact within-bucket timing. An event exactly
at round end is included in the final endpoint. Subsequent combat cannot
change the frozen results.

Modifier acquisitions (including repeat stacks), deaths, and revives retain
their exact host-clock time. Boss spawn is recorded only after a successful
spawn, not at its scheduled time. Boss defeat and round start/end are recorded
as world moments. Buttons filter world, modifier, and survival markers; hiding
a player also hides their moments. Click a vertical marker or the chronological
moment list to inspect it, including coincident events.
Upgrade icons reuse the modifier catalog's Material Icons glyphs and overlay
the plot at the exact acquisition time, colored for their player. Nearby
acquisitions stack into separate lanes; a scrollable overlay keeps dense
clusters accessible without covering the whole plot. Hiding modifiers or
a player also hides their icons. Repeated acquisitions retain separate icons.
Deaths show skull icons at their exact timestamps in the same overlay, with
player-colored borders. The Deaths / revives filter also hides these skulls.

Compared with one-minute buckets, 15-second buckets use at most four times as
many aggregates and chart points, but still do not retain raw combat events.
Ten minutes produce 41 points per player/stat, including the starting point.

New gameplay events should call `GameManager.RecordRoundMoment(label)` on the
host when they actually happen. This is separate from `TimelineEvents`, which
may include scheduled events that never occurred.

Timeline boundary and pipeline calculations are covered by the existing
test executable, alongside 15-second boundaries, partial/instant rounds, quiet
buckets, snapshot isolation, invalid inputs, and a million-event aggregation
check (forty retained buckets and forty-one chart points), exact-time level
steps, and cumulative category/total alignment:

```powershell
dotnet run --project Tests\DamageFramework.Tests.csproj -p:EngineDirectory="<s&box install>"
```

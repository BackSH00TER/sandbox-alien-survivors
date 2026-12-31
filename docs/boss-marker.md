# Boss direction marker

The gameplay HUD shows a red **BOSS** arrow and horizontal distance in metres
whenever an active local player and a living boss exist in an active round.
It stays visible for a dead player's spectator camera too. No marker is shown
in the lobby (no active game manager), after round end, or without a living,
enabled boss. Target state is rebuilt every UI tick, never retained as an
entity reference across deaths, removal, replacement, or scene changes.

The living event boss recorded in `GameManager.Round.Boss` takes priority
when `BossSpawned` is true. This uses the replicated `GameRoundState` that
survives host migration. If that reference has not replicated yet or is
unavailable, the nearest living `GameEnemyBoss` is
selected by horizontal distance, with object GUID breaking equal-distance
ties deterministically. The local player's own object is always excluded.

`BossMarkerTarget` is a per-tick value snapshot for those selection rules,
not another marker renderer or projection type. `BossMarkerRules` only
chooses the target; the existing framework does not choose a current boss.
`GameBossMarker` passes that target to the same `GameObjectiveMarker` used
by weapon crates, dropships, revive flares, and teammates. There is no
boss-specific arrow markup, stylesheet, or copy of the edge-clamping math.
The presentation path is `GameBossMarker` -> `GameObjectiveMarker` ->
`ObjectiveMarkerLayout` -> `ScreenIndicatorLayout.ClampToEdge`.

The marker reuses `GameObjectiveMarker`'s icon, label, distance, and shared
projection. Onscreen, the arrow sits above the boss's ground position and
points down; near the top edge it sits below and points up. Offscreen it
intersects the safe viewport edge and points toward the boss. Camera-space
right/up handles targets behind or on the camera plane without mirrored or
infinite perspective coordinates; a target directly behind uses a stable
downward cue. Rotation is calculated in pixels, not normalized coordinates,
so diagonals stay correct on wide and portrait viewports.

Shared objective markers (weapon crates, dropships, revive flares, and bosses)
now use safe logical-pixel insets of 64 horizontally and 80 vertically,
capped at one quarter of very small viewports. The top inset is 200 so markers
stay below the event timeline and the boss status line. Onscreen separation is 76
logical pixels, capped at 15% of viewport height. Other marker content and
eligibility are unchanged. Existing HUD children keep their relative paint
order: the new marker is before crate/revive/dropship markers, modifier
selection, and end-of-round stats, and never intercepts input.

`ObjectiveMarkerLayout` delegates edge intersection to the generic
`ScreenIndicatorLayout.ClampToEdge` primitive and uses its shared placement
type. The helper is shared with the teammate indicators from PR #51:
teammates retain their avatar, 48-pixel side and bottom margins, and offscreen-only layout,
while bosses retain their larger margins and always-visible behavior.
`GameObjectiveMarker` uses `ScreenIndicatorLayout.Calculate` in its
`OffscreenOnly` branch and `ObjectiveMarkerLayout.Calculate` in its normal
branch. Both HUD mounts and all marker test registrations are retained.

## Validation

Run the production targeting and projection math tests with:

```powershell
dotnet run --project Tests\DamageFramework.Tests.csproj -p:EngineDirectory="<sbox>" -- --filter "marker"
```

The `--filter` argument accepts one case-insensitive name substring; `marker`
selects both boss-target and objective-placement tests. Omit the argument for
the full suite. No matches fails rather than reporting a zero-test success.

The focused tests cover scheduled/fallback selection, deterministic ties,
dead/disabled/destroyed/replacement/self targets, end-of-round gating,
onscreen/top-edge arrows, eight edge directions across five viewport sizes,
aspect-correct angles, camera-plane/behind-camera/degenerate directions,
and viewport initialization/resize. Edge error must be below 0.01 logical
pixels and collinearity error below 0.00001. These are executable math tests,
not proof of rendered UI behavior. A shared-helper regression also verifies
normalized legacy edges and distinct teammate/boss margins and visibility.

For in-engine verification, spawn a boss during a round, move it across all
screen edges and behind the camera, resize between wide and portrait views,
and confirm the arrow remains visible and points toward it. Check simultaneous
bosses (event-owned priority, then nearest fallback), death/destruction,
round end, and returning to the lobby. Confirm weapon crate, dropship, revive,
teammate, healthbar, upgrade, and stats overlays retain their intended order
when those features are present.

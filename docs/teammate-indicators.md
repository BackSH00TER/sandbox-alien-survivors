# Offscreen teammate indicators

The gameplay HUD shows a Steam avatar and cyan outward-pointing arrow when a living,
remote-owned `GamePlayer` leaves the viewport. The local player, ownerless objects,
dead teammates and players whose round ended are excluded. Indicators disappear
when the teammate returns onscreen or disconnects.

The layer is noninteractive and clears/rebuilds its presentation each tick. It is
hidden without a local living player or camera, while paused or the debug panel
is open, and after the round ends. It stays visible during upgrade selection,
behind the upgrade cards. It does not show
spectating UAVs as living teammates.

`GameTeammateIndicators` only collects eligible targets. It reuses the existing
`GameObjectiveMarker` (also used by weapon crates, dropships and revive flares)
with `OffscreenOnly=true`, `AvatarSteamId` set to the owner's Steam ID, and
`ShowDistance=false`. Other callers retain their existing icon, label, distance,
onscreen offset and normalized edge margins by default. `MarkerColor` controls
the arrow and avatar border. New offscreen-only targets can use the same component
without duplicating projection, placement, arrow rendering or avatar styling.

`ScreenIndicatorLayout` intersects the direction with an inset viewport rectangle.
Both objective markers and avatar markers share its `ClampToEdge` implementation.
The 48 UI-pixel inset keeps the 76-pixel avatar/arrow assembly inside normal
viewports. The top inset is 178 UI pixels so the assembly stays below the event
timeline and the boss status line. Pixel-space direction preserves arrow angles on ultrawide and portrait
displays. The inset scales down for tiny/minimized windows. Behind-camera and
camera-plane targets use camera-space right/up instead of mirrored/singular
perspective projection; exactly behind falls back to the bottom edge. The engine
clamps the projection of offscreen targets to exactly the viewport edge, so a target
on the edge counts as offscreen and also uses camera-space right/up.

## Validation

Run the focused executable tests from the repository root:

```powershell
dotnet run --project Tests\DamageFramework.Tests.csproj -p:EngineDirectory="<sbox installation>" -- --filter "teammate indicators"
```

In a multiplayer game, move a remote player beyond each viewport edge, behind the
camera, and back onscreen; repeat after resizing and at ultrawide/portrait aspect
ratios. Confirm the avatar remains upright and the arrow points toward the player.
Check remote death/revive, disconnect/reconnect, local death, upgrade selection,
pause/debug menus, round-end stats and lobby transitions for stale markers. Check
host and client views independently. This presentation adds no RPCs or replicated state.
The focused suite also checks that shared edge placement preserves existing
objective-marker positions and arrow angles, including the zero-direction case.

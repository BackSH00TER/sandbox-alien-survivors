# Day and night

The game scene has a cosmetic ten-minute cycle: authored sunny noon, warm dusk,
cool night, warm dawn, then noon again. `GameDayNightCycle.DurationSeconds` is
configurable on the game manager (minimum ten seconds for accelerated previews).
The host snapshots this duration and the original noon lighting into the
replicated round state once per round, so a late join never treats an already
tinted scene snapshot as its sunny baseline.
Changing the inspector value affects the next round, not a running session.

Every peer samples the existing host-owned round clock, including late joins.
The cycle starts at noon each new round and freezes when the round ends.
The lobby stays unchanged. Disabling or removing the component restores the
original scene lighting; re-enabling resumes the current shared time.

The existing native directional sun moves and changes intensity/color, its
ambient sky light retains a blue visibility floor, and the native 2D skybox
smoothly changes tint. A local native directional moon light fades in at night
to keep enemies and ground readable and is removed on disable/destruction.
Noon preserves the scene's original rotation, intensity,
colors, sky material and environment probe. No combat statistics, calendar,
weather probabilities or gameplay event slots change.

## Lighting ownership

`GameDayNightCycle` is the only writer of the sun's world rotation, light color,
intensity and ambient `SkyColor`, and the skybox's `Tint`. Existing `GameFog`
continues to own height-fog opacity. Do not restore an old captured sun/sky value
when weather ends: that would overwrite the current time of day.

Overcast/cloud shadows can independently multiply rendered lighting with a
native `LightModulator` and destroy their owned modulator on cleanup. They do
not write these baseline properties. This cycle requires no unmerged weather
implementation or additional weather scheduling.

## Validation

Run the focused runner with an engine installation:

```powershell
dotnet run --project Tests\DamageFramework.Tests.csproj -p:EngineDirectory=D:\SteamLibrary\steamapps\common\sbox -- --filter daynight
```

It covers wrap boundaries, accelerated durations, bounded symmetric smooth
transitions, invalid input, and source/scene guards for replication and cleanup.
Source guards do not simulate multiplayer transport. In the editor, check
sunny noon against the original scene, run an accelerated cycle, confirm enemies
and ground remain readable at midnight, stop/restart the round, and separately
check a late join and weather clearing during night.

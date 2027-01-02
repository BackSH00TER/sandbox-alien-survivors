# Sound coverage and resources

Audit baseline: main `925363b5060e295f31969ee94767f18f04ef038d`.
Integration base: main `8e38dc8c3707d07118fc6153963dc1ab259fe26b`.
The integration includes PR99 weather and PR113 softer crate airflow; historical
baseline and original PR112 recording evidence below remain distinguished.
“Inspected” means source wiring and actual local WAV files were checked, **not**
heard in a native game or confirmed over the network. Paths below are relative
to `Assets`; `.sound` events reference compiled `.vsnd` resources derived from
the matching local `.wav`, not missing downloadable recordings.

## Inventory

| Scenario | Baseline / change | Event -> actual source | Playback evidence |
| --- | --- | --- | --- |
| Weapon crate descent/landing | Missing at baseline; PR112 delivery and PR113 softer airflow are merged into the integration base. No duplicate added here. | Current `CrateFall`: `sounds/crate_fall.sound` -> five-second `crate_fall.wav`, volume 0.1 / pitch 1; unchanged `CrateLand`: `sounds/crate_land.sound` -> `grenade_bounce.wav`, volume 0.7 / pitch 0.55. Original project synthesis. | Original PR112 recording independently decoded/measured below; PR113 sustained-handle/recording checks are owner-reported. Remote-client/late-join testing remains unverified. |
| Weapon-aircraft approach | Aircraft remains silent; PR112's released real crate owns descent/landing cues, not another aircraft broadcast. | No aircraft approach event; a separate original engine cue remains a recommendation | Inspected ownership; no audible aircraft coverage claimed |
| Supply/weapon crate nonlethal attack | Missing; now a short wooden impact. Shared `GameSupplyCrate` hook uses `!isKill`, with no kind filter. Lethal hits play break only. | `sounds/crate_hit.sound` -> `crate_hit.wav` (new original) | Native production Supply **and** Weapon spawns each verified one nonlethal impact / lethal break only; remote untested |
| Crate break | Already covered; preserved | `sounds/crate_break.sound` -> `crate_break.wav` (original synthesis) | Host-only broadcast inspected; prior PR94 two-player trace reported delivery |
| Pistol | Already covered; preserved | `sounds/weapon_pistol.sound` -> `gunshot.wav` (legacy recording) | Per-attacker broadcast inspected; prior PR94 multiplayer trace, not listening |
| Rifle / shotgun | Both reused `gunshot.wav`; rifle differed only in volume, shotgun in pitch/volume. Now distinct short rifle crack and long low shotgun report; old recordings/events remain unchanged. | `sounds/rifle_report.sound`, `shotgun_report.sound` -> respective new original WAVs | Existing per-attacker attack path preserved; new mix not yet heard natively |
| Bat | Already covered; preserved | `sounds/weapon_bat.sound` -> `weapon_bat.wav` (original synthesis) | Prior PR94 two-player trace reported all swings |
| Fire modifier | Missing; now ignition only when the first live burn stack starts, not every tick/stack | `sounds/fire_ignite.sound` -> `fire_ignite.wav` (new original) | Host-only broadcast inspected |
| Electric modifier | Missing; now a brief buzz at the shock arc endpoint; global 50ms effect throttle limits chains/hordes | `sounds/electric_shock.sound` -> `electric_shock.wav` (new original) | Existing host-only arc broadcast inspected |
| Plasma modifier | Already covered on three-charge rupture; preserved. Ordinary charge impacts deliberately retain weapon/enemy hit sounds. | `sounds/plasma_rupture.sound` -> `plasma_rupture.wav` (original synthesis) | Host-only rupture broadcast inspected |
| Statistical modifiers (damage, rate, spread, range etc.) | No separate proc exists; preserve weapon rhythm rather than stack redundant sounds. Ice/poison are not implemented. | Equipped weapon sound | Inspected only |
| Enemy hits / kills | Already covered; directional hits and all killing health damage use existing blood RPC. Nonlethal damage-over-time stays quiet. | `sounds/enemy_hit.sound` -> `enemy_hit.wav`; `enemy_death.sound` -> `enemy_death.wav` (legacy slime recording) | Existing RPC is unreliable; loss remains possible. Prior PR94 two-player trace, not listening |
| Explosive enemies / grenades / sentry destruction | Already covered at actual detonation, not each warning frame. Preserve intentional fuse silence. | `sounds/explosion.sound` -> `explosion.wav` | Synced `HasExploded` plus peer `_blastHeard` latch inspected; PR94 reported seven replicated blasts |
| Dropship destruction | Already covered; preserved | `sounds/explosion.sound` -> `explosion.wav` | One guarded host broadcast inspected; no new multiplayer proof |
| Weather | Missing at audit baseline; PR99/Trello165 rain/wind/snow ambience is merged into the integration base. Do not duplicate its loops. Fog4 has no supplied loop. | Rain5 / Wind6 / Snow7: `GameWeatherState` original filtered-noise `SoundStream`, mono 22050Hz, not `.sound`/WAV resources; nonspatial maximum rain 0.3 / wind 0.2 / snow 0.07 times event strength | Prior native wind active/nonzero-volume check reported; fresh lifecycle checks did not independently assert audio handles. Silent recordings; no listening or actual multiplayer/late-join proof |
| Flaregun launch | Missing; now launch puff after successful host network spawn | `sounds/flare_launch.sound` -> `flare_launch.wav` (new original) | Host-only broadcast inspected |
| Flare sizzling | Missing; now quiet spatial hiss follows flare and dims with its light | `sounds/flare_sizzle.sound` -> `flare_sizzle.wav` (new original, two seconds) | Native one-voice, disable/re-enable, destroy, expiry and injected round-state guard verified; actual remote/claim/round-reset playtests not performed. Not a seamless authored loop. |
| Player hurt / death / revive | Already covered; preserved. Landed enemy punch intentionally substitutes punch impact for hurt. | `sounds/player_hurt.sound`, `player_death.sound`, `player_revive.sound` -> matching WAVs; `enemy_punch.sound` -> `enemy_punch.wav` (legacy punch recording) | Mixed host broadcast/synced-death paths inspected; PR94 trace covered hurt/revive |
| Loot / XP / level / round results | Already covered; preserved | `sounds/loot_pickup.sound`, `xp_pickup.sound`, `level_up.sound`, `round_won.sound`, `round_lost.sound` -> matching original WAVs | Loot/results host broadcast; XP/level owner-local. Inspected; PR94 traced loot |
| Upgrade / reroll / lobby-ready buttons | Already covered; preserved | `sounds/ui_click.sound` -> `ui_click.wav` (original synthesis) | Local UI playback inspected. Other menu buttons remain optional, not blanket-added. |
| Sentry firing / dropship approach | Remaining meaningful gaps; do not pretend these have weapon audio merely because their bullets use common gameplay helpers. | Recommend a separate low-volume original mechanical burst / finite engine approach, using the same generator | Not implemented or natively tested |

PR112's host owns delivery height/speed/clock and synchronized `IsLanded`.
Each peer owns one positional falling handle at its rendered airborne position,
repeating the finite whoosh only after it ends; this is not a gapless sample loop.
PR113 now supplies a sustained five-second sample, so normal descent does not
repeat the original short grenade-derived cue.
Only a peer that observed descent plays the landing thud. Already-grounded late
joins/direct grounded spawns do not replay it. Landing stops the falling sound
and removes the parachute; disable, deletion and round end stop both handles.
This is the delivery owner's implementation merged at
`8bb2870cc8a2f3f2bf5c3cc00df935e4d50722d6`, not a new 173 effect.

Correction: the [original published native recording](https://github.com/user-attachments/assets/6a2aa8a5-d71d-47bb-8667-9dcea26e1125)
is **not silent**. Its 6.80-second, 44.1kHz stereo AAC track decoded successfully
with the installed native AAC decoder. Browser AAC decode failure/zero decoded
byte counters are not silence evidence. The delivery owner reports
repeated whooshes then a stronger landing thud. Independent native AAC-to-PCM16
decoding confirmed whole-clip peak 0.47076416 / RMS 0.01811175, with the peak at
2.95857 seconds. Falling (0.1–2.8s) measured peak 0.13162231 / RMS 0.02065868;
landing (2.94–3.15s) measured peak 0.47076416 / RMS 0.06536114. Decoded PCM from
4 seconds to the end was exactly zero. Owner-reported native master mixer
peaks were 0.23973 falling / 0.82102 landing near the listener and exactly zero
20,000 units away, outside the configured 5,000-unit distance. Those native mixer
measurements were not independently repeated here; the PCM measurements above
were. This recording proves
delivery audio, **not** this PR's new crate-hit/flare/modifier/gun effects or
remote-client playback. Subjective listening is still not claimed.

The user-approved refinement is now merged through
[PR113](https://github.com/BackSH00TER/sandbox-alien-survivors/pull/113), head
`9558b8c0d9438e766700a9d10f228a2b2dcfe317`: `crate_fall.sound` -> original
five-second `crate_fall.wav` airy whoosh, volume 0.1 / pitch 1, synthesized with
independent seed 174. Normal descent uses one handle rather than short grenade
repetitions. It is not the source merged in PR112 or a change in this PR.
The owner reports build zero errors / 20 warnings, managed ten / native seven
groups passed, culling/cleanup verified, and approved native audio attached with
a static backdrop; browser H264 playback, full AAC decoding and published/local
hash match verified. These are PR113 owner receipts, not independently repeated
here. Its source is included in the integration base, but those tests were not
rerun here. Remote/late-join remains unverified. Landing, hit/break hooks
and aircraft behavior are unchanged.

Weather provenance is pinned to PR99 head
`fb5b8f51214980feb5474da6051a32afd752ce2b` (now merged into the integration base).
Its wetness follow-up changed no audio. `GameWeatherState.BuildVisuals` starts
one local stream per visual root; `UpdateAudio` feeds quarter-second noise
buffers, with faster rain hiss, slower wind rush and quiet wind-like snow.
`GameWeatherEnvelope` supplies the shared 90-second age/entry-exit fades and
variable strength. Host-owned active/kind/clock state drives peer-local strength;
kind changes clean the previous root before rebuilding. Expiry, round end,
disable and removal stop the handle, close the stream and reset buffer/filter
state. These are the weather owner's reported source/lifecycle findings;
there are no missing downloadable event files or third-party loop recordings.

## Source, licensing and setup

- New audio is original deterministic procedural synthesis in
  [the repository generator](../Tools/generate_sounds.py), with an independent
  seed that does not change existing generated sounds. No third-party download,
  account, purchase, attribution requirement or external service was introduced.
  Regenerate only these additions:

  ```powershell
  python Tools\generate_sounds.py --only crate_hit flare_launch flare_sizzle fire_ignite electric_shock rifle_report shotgun_report
  ```

- [Merged PR73](https://github.com/BackSH00TER/sandbox-alien-survivors/pull/73)
  identifies legacy recordings as `dev_guy-semi-automatic-riflepistol-shot-389472`,
  `universfield-classic-punch-impact-352711` and
  `universfield-slime-impact-352473`, and explicitly leaves their licenses
  unchecked. Local files exist, but verified source URLs, license text and
  attribution permissions do not. **Do not treat their presence as license
  approval or download replacements from guessed library links.** Before release,
  recover their original source pages/license evidence or approve replacing them
  with original synthesis. This change preserves those files.
- The installed engine content catalog includes
  `weapons/m4a1/sounds/m4a1_shoot.sound` and
  `weapons/crowbar/sounds/crowbar.hit.sound`, but engine-file presence alone
  does not prove project mounting, packaging rights or resolution on another PC.
  No such dependency was added. Original checked-in WAVs are the reproducible
  choice for current gaps; natural recordings would require a verified source
  URL/license/attribution before import.

## Playback constraints and validation

World additions use the existing 1400-unit minimum / 5000-unit maximum physical
attenuation for the overhead camera, modest event volumes, no reverb/occlusion
cost and mono 44.1kHz PCM. Effect one-shots retain the shared 50ms throttle.
Gunshots retain PR94's 25ms **per-attacker** throttle and existing broadcast;
there is no extra sound on bullet spawn or each shotgun pellet.
Flare sizzle bypasses the one-shot throttle only for its single owned voice,
never broadcasts frame-by-frame, and retains authored volume while dimming.
No new long-lived static audio cache or weather audio framework is introduced.

Focused managed checks:

```powershell
dotnet run --project Tests\DamageFramework.Tests.csproj -p:EngineDirectory="<sbox installation>" -- --filter sound
```

These verify throttling, trigger/cleanup source contracts and actual distinct
spatial source files; source-contract checks are **not** engine playback tests.

Actual isolated s&box checks passed with
[the native fixture](../Tests/Native/SoundCoverageChecks.cs) in a playing `game`
scene: all seven new event/source resources resolved; production Supply and Weapon
crate spawns each played one nonlethal impact and lethal break only; flare update did not layer voices,
disable/re-enable resumed correctly, destroy and expiry stopped the sound, and
an isolated injected manager verified the round-state guard. These inspect
native sound handles, not recorded output or subjective listening.
After integration, the impact fixture explicitly requests `deliveryHeight: 0f`
to isolate grounded damage from the separately tested delivery lifecycle.
Integration validation passed all 198 managed tests and the game build (zero
errors / 20 existing warnings), with scoped formatting and manual conflict
review. Native playback checks were not rerun after this base update.

For this PR's new effects, native listening, channel-budget/culling behavior, remote client delivery,
actual UAV claim/round-reset playtests and a genuine audio recording remain
separate acceptance checks. The independently decoded PR112 recording above
does not cover these additions. No silent GIF or synthesized audition was
presented as a gameplay recording.

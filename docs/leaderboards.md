# Lobby statistics and leaderboards

The lobby displays the top 10 players by host-credited enemy kills, with all-time
and current-calendar-month (UTC) views. Personal and global cumulative kill
totals always remain all-time. Boss kills are the existing `kills.enemy.Boss`
breakdown, not a second death counter. A boss contributes once, to its credited
killer; this is not a sum of every participant's victory count. Unattributed
kills are not included. Missing platform data is shown as `--`, never as a
fabricated global zero.

Boss completion is recorded for connected game participants, including dead
teammates, at the validated match boss's death. The time is the existing round
clock from round start, not time since boss arrival. `boss_completion_seconds`
stores that elapsed time with `players` metadata for the distinct connected
participant count. The lobby shows the local player's latest completion. There
is deliberately no invented speedrun ranking or alive-player requirement.

## Platform contract and publication

This uses established s&box `Sandbox.Services.Stats` and
`Sandbox.Services.Leaderboards.GetFromStat`, not a custom backend:

- `kills`: submit only newly credited kills; leaderboard uses Sum, descending.
- `kills.enemy.Boss`: submit only newly credited boss kills; totals use Sum.
- `times_revived`: submit only new received revivals from the existing round
  counter; the platform definition must use Sum.
- `level`: submit actual reached levels as individual values; the platform
  definition must use Max, not Sum. The adapter reads `GamePlayer.Level` and
  the last host-authored `HistoryLevels` entry, never `Get(GameStatKeys.Level)`
  because level history is not stored in the round totals dictionary. Peak
  levels are not added across runs. When the pawn has already been destroyed,
  recorded level history remains available for final submission.
- `boss_completion_seconds`: one value per connected participant per victory,
  with `players` metadata; the personal completion query uses Last.

Create display definitions for these identifiers in the published game's
**Services > Stats** page. No paid backend, secret, special deployment or
leaderboard schema is necessary. Native APIs accept undeclared stat names, but
display definitions should still be configured by the package owner. The
project is configured as `waypoint.alien_survivors`, with Workshop ID
`3867038167`, in the owner's upstream project metadata. That configuration
does not verify publication, achievement bindings or successful ingestion.
Editor/local packages display an explicit unavailable state and never submit
test data. This adapter does not publish the game or configure platform services.

The monthly board filters the platform submission timestamps, not the original
kill times. The current game performs one-second local-owner submission checks;
offline/delayed submissions can land in a later month. Counters and boards are
eventually consistent; Refresh waits for pending platform ingestion first.
All-time cumulative totals are not derived from the visible top 10.

## Authority, privacy and failure limits

`GamePlayerStats` remains the sole host-authored combat instrumentation.
Only the local Steam owner submits its replicated values: a host never writes
another player's account. The stable, replicated round GUID survives host
migration; existing departed-player restoration continues the same round totals.
Completion state and its participant set are host-authored and replicated too.
Each local account/round has a private checkpoint in the game's data filesystem,
so scene reloads, reconnects and stale replicated totals cannot replay a batch.
No Steam IDs or display names are added to stat metadata; public leaderboard
names/IDs come from the platform's existing API. Private checkpoint filenames
contain the local account ID and round GUID; do not upload them as evidence.

The native client API exposes no server-authoritative account writer or
backend idempotency key. A local write-ahead checkpoint intentionally favors
not double counting over retrying an ambiguous submission. A crash between
checkpointing and ingestion can lose that batch; deleting local data can replay
it. Modified clients/hosts can cheat. This is **not** exactly-once, anti-cheat or
transactional backend persistence. Inactive/disconnected clients cannot submit
new progress until they return to the same round; missed final snapshots can
lose credit. Platform failures are not grounds for claiming global totals were
updated. A stronger guarantee needs platform support, not a local imitation.

Trello66 owns this adapter, existing stat instrumentation and round metadata.
Trello115 owns achievement definitions/consumers only; it needs no new combat
hooks. `kills` Sum, `times_revived` Sum and actual `level` Max are the shared
platform contract. The latter two are approved persistence extensions for the
user-created achievement definitions, not new gameplay counters. Trello115 owns
its separate life-state/manual achievement consumer and flare launcher/success
attribution in `GameReviveFlare` plus `GamePlayer.FireReviveFlare`; Trello66 does
not add alive-time fields or edit those hooks.

The existing checkpoint format upgrades without replaying submitted kills or
completion records; absent revival/level fields start with no submitted progress.
Stat-mode achievement unlocking still requires the actual published package
and platform definitions. The configured project identifier alone does not
establish that those definitions are correctly bound or that ingestion succeeds.

## Validation

Run the existing console test project with `--filter "stat submission"` for
checkpoint/replay/delta cases and `--filter "round clock"` for replicated round
wiring. Native service ingestion, multiplayer host migration and the rendered
lobby require coordinated isolated engine validation. Unit tests do not prove
platform publication, authentication, network delivery or visual correctness.

API references:
[Stats](https://sbox.game/dev/doc/services/stats) and
[Leaderboards](https://sbox.game/dev/doc/services/leaderboards).

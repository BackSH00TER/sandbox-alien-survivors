# Achievements

These are the six owner-created platform definitions. This integration does not
create or rename achievements. All six currently award **5 points** each.

| Ident | Mode | Requirement / expected platform setup |
| --- | --- | --- |
| `alien_hunter` | Stat | Kill 100 enemies across runs: target `kills`, **Sum**, minimum 0, maximum 100. |
| `back_in_the_fight` | Stat | Be revived once: target `times_revived`, **Sum**, minimum 0, maximum 1. This credits the revived player. |
| `level_twenty` | Stat | Reach level 20 in a round: target `level`, **Max**, minimum 0, maximum 20. Submit actual player level, not a sum of level gains. |
| `boss_slayer` | Manual | Defeat the boss: every connected round participant receives credit, including dead teammates. It is not limited to the killing blow. |
| `hold_the_line` | Manual | Stay continuously alive for 300 seconds in one run. Death or a new connection starts a new life; dead, disconnected and lobby time do not count. |
| `revive_teammate` | Manual | A flare launched by the player successfully revives a different player. Picking up a flare without a successful revival does not qualify. |

## Dependencies and platform setup

The separate Trello66 statistics integration owns **all** stat submissions,
including the `times_revived` and `level` extensions needed here. Achievements
must not introduce another stats writer or duplicate combat/revival counters.
`GamePlayerStats.Get("level")` does not expose the current level; the existing
player level/history is the source. Boss killing blows remain the separate
`kills.enemy.Boss` statistic and must not drive the shared `boss_slayer` award.

The owner's project metadata identifies `waypoint.alien_survivors`. Its
[public achievement definitions](https://public.facepunch.com/sbox/achievement/list?package=waypoint.alien_survivors)
were checked and contain all six idents, the three expected source-stat names,
thresholds and 5-point scores. The response does not expose stat aggregation.
On the package's **Services > Achievements** page, verify the aggregation above,
especially **Max**, not Sum, for `level_twenty`. Progress display is enabled for
the three stat achievements. Define stat display metadata under **Services > Stats**.
Actual runtime `Game.Ident`, successful stat ingestion and confirmed unlocks
must still be checked in the published game; reading definitions does not prove
those paths work. Do not invent or replace the owner's published organization.

Stat achievements automatically unlock through the platform after ingestion;
there are no manual unlock calls for them. The manual consumer uses the supported
`Sandbox.Services.Achievements.Unlock` API only for the local account and only
when the published definition is available. Requests are not confirmations:
the platform's `IsUnlocked` state is authoritative, and unconfirmed requests are
retried at a bounded interval. Missing definitions are logged explicitly.
Editor/local packages do not send unlock requests or submit test statistics.
Retired map achievement APIs must not be used.

## Manual evidence

The host replicates a separate round-local achievement state. Continuous-life
tracking reads the existing death total and round clock; it does not add another
death counter. Connection identity prevents reconnect time from qualifying.
Only transitions and earned flags need replication. Host migration resumes from
replicated evidence; a changed connection conservatively starts a fresh life.

Successful flare claims retain the launcher's account identity for attribution.
Failed, expired, unattributed and self-revival cases do not grant rescuer credit.
The existing host-authored boss victory roster supplies shared boss credit,
including dead participants and excluding players joining after victory.

The host is trusted gameplay authority, not a tamper-proof backend. Platform
delivery, migration/reconnect transport and visible native unlock notifications
require runtime verification; pure rule tests alone do not prove them.

# Sentry remaining life

The sentry expires when its host-synchronized `Age` reaches `LifetimeSeconds`
(30 seconds by default). It has no ammo pool. A thin gold sliding bar directly
underneath the existing blue health bar shows the remaining fraction of that
same lifetime. It has no label or numeric countdown.

Both age and configured lifetime are replicated from the host, so clients and
late joiners use the original placement clock, not a new local countdown.
Negative clock offsets clamp to a full bar; expired or nonfinite state does not
render. Dead, inactive and despawned sentries disappear from the HUD, as do all
indicators outside an active round.

Like target health bars, this overlay uses fixed screen-space sizing, ignores
pointer input, and hides offscreen or behind-camera anchors rather than pinning
misleading time bars to the screen edge. The HUD clips at the viewport boundary.
Exact edge projections are hidden too, because the engine clamps offscreen
projections to those edges.
The dark backing, thinner track and gold fill distinguish lifetime from health.
Both bars share one above-turret healthbar stack and world anchor; armor remains
below them. Other target healthbars do not show a lifetime track.

This changes presentation and replication of configured duration only. Host
expiry, firing rate, damage, health, cleanup and destruction behavior are unchanged.

## Native verification

Run `Tests/Native/SentryLifetimeChecks.cs` through the engine's `run_csharp`
tool in a fresh, isolated host play session of `scenes/game.scene`. It uses the
production sentry spawn and unchanged 30-second expiry, checks offscreen
recovery and real health damage, and records camera frames and timing samples
to the tool's exchange directory. Stop play afterward to discard test-only
spawner and player settings. This single-host check does not verify remote
clients or late joins.

# Enemy population cap

`GameEnemySpawner.MaxEnemies` defaults to 300 and is explicitly set to 300 in
the gameplay scene. It counts active, living, non-boss enemies across the
scene, including descending enemies and dropship reinforcements. Dead bodies
do not occupy slots.

Normal spawning and dropship reinforcements skip creation at capacity and
resume on their normal spawn cadence after a slot becomes available. Missed
spawns are not queued. Boss events bypass the cap, and bosses do not consume
slots.

The gameplay scene starts at one spawn per second and ramps to one every 0.3
seconds over the first 240 seconds, so pressure keeps rising until just before
the boss arrives at 300 seconds.

This change does not alter enemy AI, physics, corpse lifetime, or rendering.

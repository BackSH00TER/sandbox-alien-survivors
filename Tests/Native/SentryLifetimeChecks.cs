if (!Game.IsPlaying || !Networking.IsHost || Game.ActiveScene?.Name != "game")
{
	throw new InvalidOperationException("Run only in the turret task's isolated, playing game scene as host.");
}

var scene = Game.ActiveScene;
var managerDeadline = RealTime.Now + 5f;
while (!scene.GetAllComponents<GameManager>().Any())
{
	Check(RealTime.Now < managerDeadline, "The game manager must appear within five seconds.");
	await Task.Delay(millisecondsDelay: 100, cancellationToken: cancellationToken);
}

var manager = scene.GetAllComponents<GameManager>().Single();
manager.ShouldEndWhenAllDead = false;
foreach (var spawner in scene.GetAllComponents<GameEnemySpawner>())
{
	spawner.Enabled = false;
}

foreach (var enemy in scene.GetAllComponents<GameEnemy>().ToArray())
{
	enemy.GameObject.Destroy();
}

var playerDeadline = RealTime.Now + 5f;
while (!scene.GetAllComponents<GamePlayer>().Any(candidate => !candidate.IsProxy))
{
	Check(RealTime.Now < playerDeadline, "A local host player must appear within five seconds.");
	await Task.Delay(millisecondsDelay: 100, cancellationToken: cancellationToken);
}

var player = scene.GetAllComponents<GamePlayer>().Single(candidate => !candidate.IsProxy);
if (player.IsDead || player.IsRoundOver || manager.State != GameState.InProgress)
{
	throw new InvalidOperationException("Restart play mode before this check; it requires a fresh living player and round.");
}

if (!player.GodMode)
{
	player.DebugToggleGodMode();
}

player.Zoom = 3f;
var hud = scene.GetAllComponents<GameHUD>().Single();
var output = System.IO.Path.Combine(exchangeDirectory, "turret177-native");
System.IO.Directory.CreateDirectory(output);
var ground = player.WorldPosition + Vector3.Forward * 100f + Vector3.Left * 100f;
var sentry = GameSentry.Spawn(ground, player);
if (!sentry.IsValid())
{
	throw new InvalidOperationException("Production sentry spawn failed.");
}

async Task Settle()
{
	await Task.Delay(millisecondsDelay: 250, cancellationToken: cancellationToken);
}

void Check(bool condition, string message)
{
	if (!condition)
	{
		throw new InvalidOperationException(message);
	}
}

Sandbox.UI.Panel LifetimePanel()
{
	return hud.Panel.Descendants.Single(panel => panel.GetType().Name == "GameTargetHealthbars");
}

try
{
	await Settle();
	var lifetime = LifetimePanel();
	var projection = scene.Camera.PointToScreenNormal(sentry.WorldPosition);
	Check(lifetime.Descendants.Any(panel => panel.HasClass("lifetime")),
		$"A living fresh sentry must render the lifetime indicator. Valid={sentry.IsValid()}, health={sentry.Health}, active={sentry.Active}, age={sentry.Age}, manager={manager.State}, projection={projection}.");
	Check(sentry.Health == 300f && sentry.LifetimeSeconds == 30f, "The original health and lifetime tuning must remain unchanged.");
	var bar = lifetime.Descendants.Single(panel => panel.HasClass("lifetime"));
	Check(bar.Box.Rect.Width > 0f && bar.Box.Rect.Height > 0f, "The real lifetime bar must have visible layout dimensions.");
	var vitals = lifetime.Descendants.Single(panel => panel.HasClass("sentry"));
	var healthBar = vitals.Descendants.Single(panel => panel.HasClass("bar"));
	var healthRect = healthBar.Box.Rect;
	var lifetimeRect = bar.Box.Rect;
	Check(MathF.Abs(lifetimeRect.Top - healthRect.Bottom) <= 1f
		&& MathF.Abs(lifetimeRect.Width - healthRect.Width) <= 1f,
		"The sliding lifetime bar must sit immediately underneath health with the same width.");
	Check(!bar.Descendants.OfType<Sandbox.UI.Label>().Any(),
		"The lifetime bar must have no TIME label or countdown text.");
	var originalPosition = sentry.WorldPosition;
	sentry.WorldPosition += Vector3.Forward * 100000f;
	await Settle();
	Check(!lifetime.Descendants.Any(panel => panel.HasClass("lifetime")), "Offscreen sentries must not leave a pinned or stale lifetime bar.");
	sentry.WorldPosition = originalPosition;
	await Settle();
	Check(lifetime.Descendants.Any(panel => panel.HasClass("lifetime")), "Returning onscreen must restore the real indicator.");

	var samples = new List<object>();
	var start = RealTime.Now;
	var frame = 0;
	var previousRemaining = sentry.LifetimeSeconds;
	var damaged = false;
	using var bitmap = new Bitmap(
		width: 1280,
		height: 720,
		floatingPoint: false
	);
	while (RealTime.Now - start < 34f)
	{
		cancellationToken.ThrowIfCancellationRequested();
		if (sentry.IsValid())
		{
			if (!damaged && sentry.Age > 8f)
			{
				sentry.TakeDamage(amount: 100f);
				damaged = true;
				Check(sentry.Health == 200f, "Real damage must change health without changing the lifetime.");
			}

			var visible = SentryRules.TryGetRemainingLife(
				age: sentry.Age,
				lifetimeSeconds: sentry.LifetimeSeconds,
				remainingSeconds: out var remaining,
				fraction: out var fraction
			);
			Check(remaining <= previousRemaining && fraction >= 0f && fraction <= 1f, "The original age must monotonically deplete a clamped lifetime fraction.");
			previousRemaining = remaining;
			samples.Add(new { Frame = frame, Seconds = RealTime.Now - start, Remaining = remaining, Fraction = fraction, sentry.Health, Visible = visible });
		}
		else
		{
			Check(damaged, "The sentry must survive long enough to demonstrate independent health damage.");
			Check(!lifetime.Descendants.Any(panel => panel.HasClass("lifetime")), "Host expiry/despawn must remove the lifetime indicator.");
			samples.Add(new { Frame = frame, Seconds = RealTime.Now - start, Despawned = true });
		}

		scene.Camera.RenderToBitmap(targetBitmap: bitmap, renderUI: true);
		var file = System.IO.Path.Combine(output, $"frame{frame:D4}.png");
		var png = bitmap.ToPng();
		System.IO.File.WriteAllBytes(file, png);
		frame++;
		await Task.Delay(millisecondsDelay: 200, cancellationToken: cancellationToken);
	}

	Check(!sentry.IsValid(), "The unchanged host 30-second expiry must despawn a sentry with health remaining.");
	var report = System.IO.Path.Combine(output, "samples.json");
	System.IO.File.WriteAllText(report, Json.Serialize(samples));
	return new
	{
		Output = output,
		Frames = frame,
		Passed = new[] { "original 30s host expiry", "actual HUD visibility and offscreen recovery", "independent 300 to 200 health damage", "monotonic clamped lifetime", "despawn HUD cleanup" },
		Multiplayer = "Not exercised; this is a single-host native check."
	};
}
finally
{
	if (sentry.IsValid())
	{
		sentry.GameObject.Destroy();
	}
}

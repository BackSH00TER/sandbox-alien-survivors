if (!Game.IsPlaying || !Networking.IsHost || Game.ActiveScene?.Name != "game")
{
	throw new InvalidOperationException("Run in the isolated sound-audit editor's playing game scene as host.");
}

var scene = Game.ActiveScene;
var created = new List<GameObject>();
var handles = new List<SoundHandle>();
var passed = new List<string>();
var managers = scene.GetAllComponents<GameManager>()
	.Select(manager => (Manager: manager, Enabled: manager.Enabled)).ToList();
var position = new Vector3(
	x: 8192f,
	y: 8192f,
	z: 512f
);

void Check(bool condition, string message)
{
	if (!condition)
	{
		throw new InvalidOperationException(message);
	}
}

List<SoundHandle> Active(string name)
{
	var active = new List<SoundHandle>();
	SoundHandle.GetActive(active);
	return active.Where(handle => !handle.Finished && handle.Name.Contains(name, StringComparison.Ordinal)).ToList();
}

async Task Settle()
{
	await Task.Delay(millisecondsDelay: 80, cancellationToken: cancellationToken);
}

try
{
	foreach (var entry in managers)
	{
		entry.Manager.Enabled = false;
	}

	await Settle();
	foreach (var path in new[]
	{
		GameSounds.CrateHit,
		GameSounds.FlareLaunch,
		GameSounds.FlareSizzle,
		GameSounds.FireIgnite,
		GameSounds.ElectricShock,
		"sounds/rifle_report.sound",
		"sounds/shotgun_report.sound"
	})
	{
		var handle = Sound.Play(path, position);
		Check(handle != null && handle.IsValid && handle.SoundFile != null, $"Native sound must resolve: {path}");
		handles.Add(handle);
		passed.Add($"Native source resolved: {path}");
		handle.Stop();
	}

	var rifle = ResourceLibrary.Get<GameWeaponDefinition>("weapons/rifle.weapon");
	var shotgun = ResourceLibrary.Get<GameWeaponDefinition>("weapons/shotgun.weapon");
	foreach (var kind in new[] { GameCrateKind.Supply, GameCrateKind.Weapon })
	{
		var crate = GameSupplyCrate.Spawn(
			groundPosition: position,
			rifle: rifle,
			shotgun: shotgun,
			kind: kind,
			deliveryHeight: 0f
		);
		Check(crate.IsValid(), $"Production {kind} crate must spawn.");
		created.Add(crate.GameObject);
		await Settle();
		crate.TakeDamage(amount: 1f, hitDirection: Vector3.Forward);
		await Task.Delay(millisecondsDelay: 50, cancellationToken: cancellationToken);
		Check(Active("crate_hit").Count == 1, $"A surviving {kind} crate hit must play one impact.");
		await Task.Delay(millisecondsDelay: 250, cancellationToken: cancellationToken);
		crate.TakeDamage(amount: 100f, hitDirection: Vector3.Forward);
		await Task.Delay(millisecondsDelay: 50, cancellationToken: cancellationToken);
		Check(Active("crate_hit").Count == 0 && Active("crate_break").Count == 1,
			$"A lethal {kind} crate hit must play only break, not another impact.");
		passed.Add($"Production {kind} crate nonlethal impact / lethal break");
		await Task.Delay(millisecondsDelay: 250, cancellationToken: cancellationToken);
	}

	var flare = GameReviveFlare.Spawn(position);
	Check(flare.IsValid(), "Production flare must spawn.");
	created.Add(flare.GameObject);
	await Settle();
	var field = typeof(GameReviveFlare).GetField(
		name: "_sizzle",
		bindingAttr: System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
	);
	Check(field != null, "Flare owns its sizzle handle.");
	var first = field.GetValue(flare) as SoundHandle;
	Check(first != null && first.IsValid, "Flare must start its sizzle on this peer.");
	await Settle();
	var current = field.GetValue(flare);
	Check(ReferenceEquals(first, current), "Updates must not layer sizzle voices.");
	flare.Enabled = false;
	await Settle();
	Check(first.IsStopped, "Disabling must stop the owned sizzle.");
	flare.Enabled = true;
	await Settle();
	var restarted = field.GetValue(flare) as SoundHandle;
	Check(restarted != null && restarted.IsValid, "Re-enabling a live flare must resume sizzling.");
	flare.GameObject.Destroy();
	await Settle();
	Check(restarted.IsStopped, "Destroying/claiming must stop the owned sizzle.");
	passed.Add("Flare one-voice, disable/re-enable and destroy lifecycle");

	var expiring = GameReviveFlare.Spawn(position);
	Check(expiring.IsValid(), "Expiry probe must spawn.");
	created.Add(expiring.GameObject);
	await Settle();
	var expiringSound = field.GetValue(expiring) as SoundHandle;
	Check(expiringSound != null, "Expiry probe must sizzle first.");
	var remainingProperty = typeof(GameReviveFlare).GetProperty("Remaining");
	remainingProperty.SetValue(expiring, 0f);
	await Settle();
	Check(expiringSound.IsStopped, "Expiry must stop sizzling.");
	passed.Add("Flare expiry stops owned sound");

	var managerObject = new GameObject(enabled: false, name: "Sound round-state probe");
	created.Add(managerObject);
	var manager = managerObject.AddComponent<GameManager>();
	var round = managerObject.AddComponent<GameRoundState>();
	var roundField = typeof(GameManager).GetField(
		name: "_round",
		bindingAttr: System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
	);
	roundField.SetValue(manager, round);
	round.State = GameState.InProgress;
	var ending = GameReviveFlare.Spawn(position);
	Check(ending.IsValid(), "Round-end probe must spawn.");
	created.Add(ending.GameObject);
	await Settle();
	var managerField = typeof(GameReviveFlare).GetField(
		name: "_manager",
		bindingAttr: System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
	);
	managerField.SetValue(ending, manager);
	await Settle();
	var endingSound = field.GetValue(ending) as SoundHandle;
	Check(endingSound != null, "Round-end probe must sizzle first.");
	round.State = GameState.Ended;
	await Settle();
	Check(endingSound.IsStopped, "Round-state guard must stop sizzling.");
	passed.Add("Flare round-state guard with isolated injected manager");

	return new { Passed = passed, AudioRecording = false, RemoteClient = false };
}
finally
{
	foreach (var handle in handles)
	{
		handle.Stop();
	}

	foreach (var obj in created)
	{
		if (obj.IsValid())
		{
			obj.Destroy();
		}
	}

	foreach (var entry in managers)
	{
		if (entry.Manager.IsValid())
		{
			entry.Manager.Enabled = entry.Enabled;
		}
	}
}

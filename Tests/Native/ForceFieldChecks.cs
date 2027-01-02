if (!Game.IsPlaying || !Networking.IsHost || Game.ActiveScene is null)
{
	throw new InvalidOperationException("Run only in this task's isolated playing host runtime.");
}

var scene = Game.ActiveScene;
var manager = scene.GetAllComponents<GameManager>().FirstOrDefault();
if (manager.IsValid() && manager.State != GameState.InProgress)
{
	throw new InvalidOperationException("Run during an active round.");
}

GameObject created;
using (scene.Push())
{
	created = GameObject.Clone("prefabs/game_player.prefab");
}
created.Name = "Trello167 shield regression";
created.WorldPosition = new Vector3(
	x: 8192f,
	y: 8192f,
	z: 1024f
);
if (!created.NetworkSpawn())
{
	created.Destroy();
	throw new InvalidOperationException("Native test player must spawn on the host.");
}
var passed = new List<string>();

void Check(bool condition, string message)
{
	if (!condition)
	{
		throw new InvalidOperationException(message);
	}
	passed.Add(message);
}

try
{
	var player = created.GetComponent<GamePlayer>();
	for (int attempt = 0; attempt < 20 && player.EquippedWeapon is null; attempt++)
	{
		await Task.Delay(millisecondsDelay: 500, cancellationToken: cancellationToken);
	}
	Check(player.IsValid() && player.Scene == scene && player.EquippedWeapon is not null,
		"Real runtime prefab completes host startup.");
	Check(player.PendingModifierChoices == 0, "Fresh players have no unearned modifier choices.");
	player.AddExperience(amount: player.ExperienceToNextLevel);
	Check(player.PendingModifierChoices == 1, "An earned level-up provides the shield acquisition choice.");
	Check(!player.HasForceField && player.ForceFieldHits == 0, "Fresh round players start without shield state.");
	player.ShowAttackDebug = false;
	player.ShowAttackHitboxes = false;
	player.ModifierOptions.Clear();
	player.ModifierOptions.Add(GameModifier.ForceField);
	player.SelectModifier(offerId: player.ModifierOfferId, modifier: GameModifier.ForceField);
	Check(player.HasForceField && player.ForceFieldHits == 3, "Real host selection charges the shield.");
	var health = player.Health;
	player.Armor = 10;
	player.TakeDamage(amount: 0f);
	player.TakeDamage(amount: float.NaN);
	player.TakeDamage(amount: 10f, type: (GameDamageType)(-1));
	player.DebugToggleGodMode();
	player.TakeDamage(amount: 10f);
	player.DebugToggleGodMode();
	Check(player.ForceFieldHits == 3, "Invalid, zero and invulnerable hits do not consume charges.");
	for (int hit = 1; hit <= 3; hit++)
	{
		player.TakeDamage(amount: 10f);
		Check(player.ForceFieldHits == 3 - hit && player.Armor == 10 && player.Health == health,
			$"Absorbed hit {hit} preserves armor and health.");
	}
	Check(player.ForceFieldRechargeRemaining > 7.9f, "Depletion starts the real eight-second recharge.");
	player.TakeDamage(amount: 10f);
	Check(player.Armor == 9 && player.Health == health, "Unshielded hits retain ordinary physical armor cost.");
	player.Armor = 0;
	player.TakeDamage(amount: 10f);
	Check(player.Health == health - 10f, "Unshielded hits still damage health without armor.");
	await Task.Delay(millisecondsDelay: 8500, cancellationToken: cancellationToken);
	Check(player.ForceFieldHits == 3 && player.ForceFieldRechargeRemaining == 0f, "Real host update reactivates all charges.");
	player.TakeDamage(amount: 1f, bypassArmor: true);
	Check(player.ForceFieldHits == 3 && player.Health == health - 11f, "Explicit armor bypass also bypasses the force field.");
	await Task.Delay(millisecondsDelay: 100, cancellationToken: cancellationToken);
	var visual = player.GetComponent<GameForceFieldVisual>();
	var rings = created.GetComponentsInChildren<LineRenderer>().Where(ring => ring.GameObject.Name.StartsWith("Field ring")).ToArray();
	Check(visual.IsValid() && rings.Length == 3 && rings.All(ring => ring.Enabled), "Actual synchronized state creates three visible force-field rings.");
	visual.Enabled = false;
	await Task.Delay(millisecondsDelay: 250, cancellationToken: cancellationToken);
	var removedRings = created.GetComponentsInChildren<LineRenderer>().Where(ring => ring.GameObject.Name.StartsWith("Field ring")).ToArray();
	Check(removedRings.Length == 0 && player.ForceFieldHits == 3, "Visual cleanup destroys local rings without changing host charges.");
	visual.Enabled = true;
	await Task.Delay(millisecondsDelay: 250, cancellationToken: cancellationToken);
	var rebuiltRings = created.GetComponentsInChildren<LineRenderer>().Where(ring => ring.GameObject.Name.StartsWith("Field ring")).ToArray();
	Check(rebuiltRings.Length == 3, "A newly enabled visual reconstructs current replicated charges without duplicates.");
	player.TakeDamage(amount: 10000f, bypassArmor: true);
	Check(player.IsDead && player.ForceFieldHits == 0, "Death clears real shield charges.");
	player.TakeDamage(amount: 10f);
	Check(player.ForceFieldHits == 0, "Dead hits cannot consume or refill a shield.");
	Check(player.ReviveAt(player.WorldPosition), "Real revival succeeds.");
	player.TakeDamage(amount: 10f);
	Check(player.ForceFieldHits == 0 && player.ForceFieldRechargeRemaining > 0f, "Revival starts recharge and grace-period hits do not consume charges.");
	created.Enabled = false;
	Check(!player.Active && !player.ForceFieldVisible, "Disable hides protection.");
	created.Enabled = true;
	await Task.Delay(millisecondsDelay: 250, cancellationToken: cancellationToken);
	Check(player.ForceFieldHits == 0 && player.ForceFieldRechargeRemaining > 0f, "Re-enable cannot bypass recharge.");
	return new { Passed = passed, Count = passed.Count };
}
finally
{
	created.Destroy();
}

if (!Game.IsPlaying || !Networking.IsHost || Game.ActiveScene is null)
{
	throw new InvalidOperationException("Run only in this task's isolated playing host runtime.");
}

var scene = Game.ActiveScene;
var manager = scene.GetAllComponents<GameManager>().FirstOrDefault();
for (int attempt = 0; attempt < 40 && (!manager.IsValid() || !manager.TimelineReady || Connection.Local is null); attempt++)
{
	await Task.Delay(millisecondsDelay: 100, cancellationToken: cancellationToken);
	manager = scene.GetAllComponents<GameManager>().FirstOrDefault();
}
var owner = Connection.Local;
if (!manager.IsValid() || !manager.TimelineReady || manager.State != GameState.InProgress
	|| owner is null || manager.Round.DepartedPlayers.ContainsKey(owner.SteamId))
{
	throw new InvalidOperationException("Run in a fresh active round with no departed local player.");
}

var passed = new List<string>();
GameObject created = null;

void Check(bool condition, string message)
{
	if (!condition)
	{
		throw new InvalidOperationException(message);
	}
	passed.Add(message);
}

async Task<GamePlayer> SpawnPlayer()
{
	using (scene.Push())
	{
		created = GameObject.Clone("prefabs/game_player.prefab");
	}
	created.Name = "Trello183 progression regression";
	created.WorldPosition = new Vector3(
		x: 8192f,
		y: 8192f,
		z: 1024f
	);
	if (!created.NetworkSpawn(owner))
	{
		throw new InvalidOperationException("Native test player must spawn with its real local owner.");
	}
	var player = created.GetComponent<GamePlayer>();
	for (int attempt = 0; attempt < 40 && player.EquippedWeapon is null; attempt++)
	{
		await Task.Delay(millisecondsDelay: 100, cancellationToken: cancellationToken);
	}
	Check(player.IsValid() && player.Active && player.EquippedWeapon is not null,
		"Real prefab completes host startup and equips its starting weapon.");
	return player;
}

try
{
	var player = await SpawnPlayer();
	Check(player.Level == 1 && player.Experience == 0 && player.PendingModifierChoices == 0
		&& player.ModifierOptions.Count == 0,
		"Fresh level-one player has no unearned choice or offer.");
	var threshold = player.ExperienceToNextLevel;
	player.AddExperience(amount: threshold - 1);
	Check(player.Level == 1 && player.Experience == threshold - 1 && player.PendingModifierChoices == 0,
		"XP below the first threshold does not offer modifiers.");
	player.AddExperience(amount: 1);
	Check(player.Level == 2 && player.Experience == 0 && player.PendingModifierChoices == 1
		&& player.ModifierOptions.Count == 3 && player.ModifierOptions.Distinct().Count() == 3,
		"First earned level-up creates exactly one choice with three distinct normal cards.");

	var firstOfferId = player.ModifierOfferId;
	var firstModifier = player.ModifierOptions[0];
	player.SelectModifier(offerId: firstOfferId, modifier: firstModifier);
	Check(player.PendingModifierChoices == 0 && player.ModifierStacks(firstModifier) == 1,
		"Selecting the first earned offer consumes exactly one choice.");
	var nextThreshold = player.ExperienceToNextLevel;
	var followingThreshold = nextThreshold + player.ExperienceGrowthPerLevel;
	player.AddExperience(amount: nextThreshold + followingThreshold + 1);
	Check(player.Level == 4 && player.Experience == 1 && player.PendingModifierChoices == 2,
		"A single XP grant crossing two thresholds preserves both earned choices and leftover XP.");
	var queuedOfferId = player.ModifierOfferId;
	var queuedOptions = player.ModifierOptions.ToArray();
	player.SelectModifier(offerId: firstOfferId, modifier: firstModifier);
	Check(player.PendingModifierChoices == 2 && player.ModifierOfferId == queuedOfferId,
		"A replayed old selection cannot consume a queued choice.");

	created.Destroy();
	await Task.Delay(millisecondsDelay: 100, cancellationToken: cancellationToken);
	Check(manager.Round.DepartedPlayers.TryGetValue(owner.SteamId, out var saved)
		&& saved.Level == 4 && saved.Experience == 1 && saved.PendingModifierChoices == 2
		&& saved.ModifierOptions.SequenceEqual(queuedOptions),
		"Real departure records earned progression and the outstanding offer.");
	player = await SpawnPlayer();
	Check(player.Level == 4 && player.Experience == 1 && player.PendingModifierChoices == 2
		&& player.ModifierOptions.SequenceEqual(queuedOptions) && player.ModifierStacks(firstModifier) == 1,
		"Real owner restoration retains saved choices, cards, XP and previously picked modifiers.");
	for (int choice = 0; choice < 2; choice++)
	{
		var modifier = player.ModifierOptions[0];
		var offerId = player.ModifierOfferId;
		player.SelectModifier(offerId: offerId, modifier: modifier);
		Check(player.PendingModifierChoices == 1 - choice && player.ModifierOfferId != offerId,
			$"Restored earned choice {choice + 1} is consumed and invalidates its offer.");
	}
	created.Enabled = false;
	created.Enabled = true;
	await Task.Delay(millisecondsDelay: 100, cancellationToken: cancellationToken);
	Check(player.PendingModifierChoices == 0 && player.Level == 4,
		"Re-enabling a player cannot grant another startup choice.");
	created.Destroy();
	await Task.Delay(millisecondsDelay: 100, cancellationToken: cancellationToken);
	player = await SpawnPlayer();
	Check(player.Level == 4 && player.Experience == 1 && player.PendingModifierChoices == 0,
		"Restoring legitimately saved progress with no pending choices does not add one.");
	created.Destroy();
	await Task.Delay(millisecondsDelay: 100, cancellationToken: cancellationToken);
	manager.Round.DepartedPlayers.Remove(owner.SteamId);
	manager.Round.DepartedStats.Remove(owner.SteamId);
	var oldRoundId = manager.Round.RoundId;
	manager.StartNewGame();
	GamePlayer resetPlayer = null;
	GameManager resetManager = null;
	for (int attempt = 0; attempt < 100; attempt++)
	{
		await Task.Delay(millisecondsDelay: 100, cancellationToken: cancellationToken);
		var resetScene = Game.ActiveScene;
		resetManager = resetScene?.GetAllComponents<GameManager>().FirstOrDefault();
		resetPlayer = resetScene?.GetAllComponents<GamePlayer>().FirstOrDefault(item => !item.IsProxy);
		if (resetManager.IsValid() && resetManager.TimelineReady && resetManager.Round.RoundId != oldRoundId
			&& resetPlayer.IsValid() && resetPlayer.EquippedWeapon is not null)
		{
			break;
		}
	}
	Check(resetManager.IsValid() && resetManager.TimelineReady && resetManager.Round.RoundId != oldRoundId
		&& resetPlayer.IsValid() && resetPlayer.Level == 1 && resetPlayer.Experience == 0
		&& resetPlayer.PendingModifierChoices == 0 && resetPlayer.ModifierOptions.Count == 0
		&& resetManager.Round.DepartedPlayers.Count == 0,
		"Real new-game scene reset creates a fresh round without saved progress or unearned choices.");
	return new { Passed = passed, Count = passed.Count };
}
finally
{
	if (created.IsValid())
	{
		created.Destroy();
	}
	if (manager.IsValid() && manager.TimelineReady)
	{
		manager.Round.DepartedPlayers.Remove(owner.SteamId);
		manager.Round.DepartedStats.Remove(owner.SteamId);
	}
}

if (!Game.IsPlaying || !Networking.IsHost || Game.ActiveScene?.Name != "game")
{
	throw new InvalidOperationException("Run only in an isolated editor's playing game scene as host, with a living local player.");
}

var player = Game.ActiveScene.GetAllComponents<GamePlayer>().Single(candidate => !candidate.IsProxy);
if (player.IsDead || player.IsRoundOver)
{
	throw new InvalidOperationException("The layout fixture requires a living player and an unfinished round.");
}

var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
var stackProperty = typeof(GamePlayer).GetProperty("EffectModifierStacks", flags);
var pendingProperty = typeof(GamePlayer).GetProperty("PendingModifierChoices", flags);
var offerProperty = typeof(GamePlayer).GetProperty("ModifierOfferId", flags);
var textLayoutProperty = typeof(Sandbox.UI.Label).GetProperty("TextLayoutRect", flags);
var stacks = (NetDictionary<GameModifier, int>)stackProperty.GetValue(player);
var savedStacks = stacks.ToArray();
var savedOptions = player.ModifierOptions.ToArray();
var savedPending = player.PendingModifierChoices;
var savedOffer = player.ModifierOfferId;
var passed = new List<object>();
var hud = Game.ActiveScene.GetAllComponents<GameHUD>().Single();
var view = Editor.SceneViewWidget.Current;

void Check(bool condition, string message)
{
	if (!condition)
	{
		throw new InvalidOperationException(message);
	}
}

async Task<GameModifierPicker> Offer(GameModifier[] options)
{
	pendingProperty.SetValue(player, 1);
	offerProperty.SetValue(player, player.ModifierOfferId + 1);
	player.ModifierOptions.Clear();
	player.ModifierOptions.AddRange(options);
	await Task.Delay(millisecondsDelay: 150, cancellationToken: cancellationToken);
	return hud.Panel.Descendants.OfType<GameModifierPicker>().Single();
}

object Measure(Sandbox.UI.Panel card)
{
	var name = card.Descendants.OfType<Sandbox.UI.Label>().Single(label => label.Parent.HasClass("modifier-name"));
	var label = card.Children.Single(panel => panel.HasClass("modifier-stat-label"));
	var pips = card.Children.Single(panel => panel.HasClass("modifier-pips"));
	var key = card.Children.Single(panel => panel.HasClass("modifier-key"));
	var bounds = card.Box.Rect;
	Check(label.Box.Rect.Bottom <= pips.Box.Rect.Top, $"{name.Text}: stat label must remain above the rank pips.");
	Check(pips.Box.Rect.Bottom <= key.Box.Rect.Top, $"{name.Text}: rank pips must remain above the key.");
	var textClasses = new[] { "modifier-name", "modifier-rarity", "modifier-stat-label", "stat-before", "stat-after", "stat-arrow", "modifier-key" };
	foreach (var text in card.Descendants.OfType<Sandbox.UI.Label>().Where(text => textClasses.Any(text.Parent.HasClass)))
	{
		var rect = text.Box.Rect;
		Check(rect.Left >= bounds.Left && rect.Right <= bounds.Right && rect.Top >= bounds.Top && rect.Bottom <= bounds.Bottom,
			$"{name.Text}: complete text '{text.Text}' must stay inside the card.");
		var textLayout = (Rect)textLayoutProperty.GetValue(text);
		Check(textLayout.Width <= rect.Width + 1f && textLayout.Height <= rect.Height + 1f,
			$"{name.Text}: text '{text.Text}' must not be clipped by its label.");
	}

	return new
	{
		name.Text,
		Card = bounds,
		LabelPipGap = pips.Box.Rect.Top - label.Box.Rect.Bottom,
		PipKeyGap = key.Box.Rect.Top - pips.Box.Rect.Bottom
	};
}

try
{
	stacks[GameModifier.FireRounds] = 1;
	stacks[GameModifier.ShockRounds] = 1;
	stacks[GameModifier.PlasmaRounds] = 1;
	stacks[GameModifier.PlasmaApplicationChance] = 2;
	foreach (var size in new[] { (Width: 1280, Height: 720), (Width: 1920, Height: 1080), (Width: 2560, Height: 1440), (Width: 3440, Height: 1440) })
	{
		view.SetForceResolution(new Vector2(size.Width, size.Height));
		await Task.Delay(millisecondsDelay: 200, cancellationToken: cancellationToken);
		Check(hud.Panel.Box.Rect.Width == size.Width && hud.Panel.Box.Rect.Height == size.Height,
			"Measure the actual native viewport, not just a resized screenshot.");
		var measurements = new List<object>();
		foreach (var options in ModifierCatalog.All.Select(definition => definition.Id).Chunk(4))
		{
			var picker = await Offer(options);
			var cards = picker.Descendants.Where(panel => panel.HasClass("modifier-card")).ToArray();
			Check(cards.Length == options.Length, "Every production card must render.");
			measurements.AddRange(cards.Select(Measure));
			for (var index = 1; index < cards.Length; index++)
			{
				Check(cards[index].Box.Rect.Left > cards[index - 1].Box.Rect.Right, "Neighboring cards must retain their gap.");
			}
		}

		var expanded = await Offer(ModifierCatalog.All.Take(8).Select(definition => definition.Id).ToArray());
		var expandedCards = expanded.Descendants.Where(panel => panel.HasClass("modifier-card")).ToArray();
		Check(expandedCards.Length == 8 && expandedCards.Select(card => card.Box.Rect.Top).Distinct().Count() == 2,
			"Expanded offers must retain two rows of four.");
		foreach (var card in expandedCards)
		{
			Measure(card);
		}

		passed.Add(new { size.Width, size.Height, Cards = measurements, ExpandedRows = 2 });
	}

	var finalPicker = await Offer(new[]
	{
		GameModifier.PlasmaApplicationChance,
		GameModifier.PlasmaChargeDuration,
		GameModifier.ForceField,
		GameModifier.Vitality
	});
	var targets = ControllerFocus.FindButtons(finalPicker).Where(target => target.Panel.HasClass("modifier-card")).ToList();
	var focus = new ControllerFocus();
	typeof(ControllerFocus).GetField("_isActive", flags).SetValue(focus, true);
	focus.Cycle(targets: targets, step: 1);
	Check(targets[0].Panel.HasClass(ControllerFocus.FocusClass), "Controller cycling must highlight a production card.");
	focus.Cycle(targets: targets, step: 1);
	Check(targets[1].Panel.HasClass(ControllerFocus.FocusClass), "Controller cycling must reach the next card.");
	focus.Cycle(targets: targets, step: -1);
	var confirm = new Sandbox.UI.MousePanelEvent(
		event_name: "onclick",
		active: targets[0].Panel,
		button: "mouseleft"
	);
	targets[0].Panel.CreateEvent(confirm);
	await Task.Delay(millisecondsDelay: 150, cancellationToken: cancellationToken);
	Check(player.ModifierStacks(GameModifier.PlasmaApplicationChance) == 3 && player.PendingModifierChoices == 0,
		"The production controller-confirm click must consume the offer and apply Plasma Containment.");
	focus.Clear();
	return new { passed, ControllerFocusAndConfirm = "Passed via production cycle/click path", PhysicalControllers = Input.ControllerCount };
}
finally
{
	stacks.Clear();
	foreach (var pair in savedStacks)
	{
		stacks[pair.Key] = pair.Value;
	}

	player.ModifierOptions.Clear();
	player.ModifierOptions.AddRange(savedOptions);
	pendingProperty.SetValue(player, savedPending);
	offerProperty.SetValue(player, savedOffer + 1);
	view.SetFreeSize();
}

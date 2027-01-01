using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Sandbox;

internal static class ControllerNavigationTests
{
	private static readonly Vector2 Up = new(0f, -1f);
	private static readonly Vector2 Down = new(0f, 1f);
	private static readonly Vector2 Left = new(-1f, 0f);
	private static readonly Vector2 Right = new(1f, 0f);

	// Three cards above a centered button, like the upgrade picker, then a wide row further down.
	private static readonly Rect[] Buttons =
	{
		Button(x: 0f, y: 0f),
		Button(x: 110f, y: 0f),
		Button(x: 220f, y: 0f),
		Button(x: 110f, y: 60f),
		Button(x: 0f, y: 120f),
		Button(x: 220f, y: 120f)
	};

	internal static void Directions()
	{
		CheckMove(from: 0, direction: Right, expected: 1);
		CheckMove(from: 2, direction: Left, expected: 1);
		CheckMove(from: 0, direction: Down, expected: 3);
		CheckMove(from: 2, direction: Down, expected: 3);
		CheckMove(from: 3, direction: Up, expected: 1);
		CheckMove(from: 5, direction: Up, expected: 3);
		CheckMove(from: 4, direction: Right, expected: 5);
		var nearest = ControllerNavigation.FindNearest(rects: Buttons, point: new Vector2(260f, 130f));
		Check(nearest == 5, "A removed button must hand over to the closest one.");
		Check(ControllerNavigation.ToDirection(new Vector2(0.9f, 0.6f)) == Right, "A diagonal must use its stronger axis.");
		Check(ControllerNavigation.ToDirection(new Vector2(0.3f, 0.3f)) == Vector2.Zero, "Small stick movement must be ignored.");
	}

	internal static void Edges()
	{
		CheckMove(from: 0, direction: Left, expected: -1);
		CheckMove(from: 0, direction: Up, expected: -1);
		CheckMove(from: 5, direction: Down, expected: -1);
		CheckMove(from: 3, direction: Right, expected: -1);
		var nearest = ControllerNavigation.FindNearest(rects: Array.Empty<Rect>(), point: Vector2.Zero);
		Check(nearest == -1, "An empty menu has no closest button.");
	}

	internal static void Cycle()
	{
		CheckCycle(
			index: 0,
			step: 1,
			expected: 1
		);
		CheckCycle(
			index: 2,
			step: 1,
			expected: 0
		);
		CheckCycle(
			index: 0,
			step: -1,
			expected: 2
		);
		// The highlight is outside the cards, such as on the reroll button.
		CheckCycle(
			index: -1,
			step: 1,
			expected: 0
		);
		CheckCycle(
			index: -1,
			step: -1,
			expected: 2
		);
	}

	internal static void Repeat()
	{
		var repeat = new ControllerRepeat();
		Check(repeat.Step(direction: Right, now: 0f) == Right, "The first press must step at once.");
		Check(repeat.Step(direction: Right, now: 0.3f) == Vector2.Zero, "A held direction must wait before repeating.");
		Check(repeat.Step(direction: Right, now: 0.41f) == Right, "A held direction must repeat after the delay.");
		Check(repeat.Step(direction: Right, now: 0.45f) == Vector2.Zero, "Repeats must be spaced out.");
		Check(repeat.Step(direction: Down, now: 0.46f) == Down, "A new direction must step at once.");
		Check(repeat.Step(direction: Vector2.Zero, now: 0.47f) == Vector2.Zero, "Letting go must not step.");
		Check(repeat.Step(direction: Down, now: 0.48f) == Down, "Pressing again must step at once.");
	}

	internal static void Bindings()
	{
		var path = Path.Combine(AppContext.BaseDirectory, "Input.config");
		using var config = JsonDocument.Parse(File.ReadAllText(path));
		var bindings = config.RootElement.GetProperty("Actions").EnumerateArray().ToDictionary(
			keySelector: action => action.GetProperty("Name").GetString(),
			elementSelector: action => action.GetProperty("GamepadCode").GetString()
		);
		// Actions the game reads. The rest of the config is unused engine defaults.
		var used = new[] { "MenuUp", "MenuDown", "MenuLeft", "MenuRight", "MenuConfirm", "RerollModifiers", "DeploySentry", "Use", "SlotPrev", "SlotNext" };
		foreach (var name in used)
		{
			Check(bindings[name] != "None", $"{name} needs a controller button.");
		}

		// The picker also reads the slot keys, so a D-pad slot would pick a card while moving the highlight.
		var slots = Enumerable.Range(1, 8).Select(slot => $"Slot{slot}");
		var pressed = used.Concat(slots).Select(name => bindings[name]).Where(code => code != "None").ToList();
		Check(pressed.Distinct().Count() == pressed.Count, "Two controller actions share a button.");
		var keyboard = config.RootElement.GetProperty("Actions").EnumerateArray().ToDictionary(
			keySelector: action => action.GetProperty("Name").GetString(),
			elementSelector: action => action.GetProperty("KeyboardCode").GetString()
		);
		Check(!string.IsNullOrEmpty(keyboard["DeploySentry"])
			&& !string.Equals(keyboard["DeploySentry"], keyboard["RerollModifiers"], StringComparison.OrdinalIgnoreCase),
			"Sentry placement needs a keyboard binding distinct from modifier reroll.");
	}

	private static Rect Button(float x, float y)
	{
		return new Rect(
			x: x,
			y: y,
			width: 100f,
			height: 40f
		);
	}

	private static void CheckCycle(
		int index,
		int step,
		int expected
	)
	{
		var actual = ControllerNavigation.Cycle(
			index: index,
			count: 3,
			step: step
		);
		Check(actual == expected, $"Stepping {step} from card {index} must reach {expected}, got {actual}.");
	}

	private static void CheckMove(
		int from,
		Vector2 direction,
		int expected
	)
	{
		var actual = ControllerNavigation.FindNext(
			rects: Buttons,
			current: Buttons[from],
			direction: direction
		);
		Check(actual == expected, $"Moving {direction} from button {from} must reach {expected}, got {actual}.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

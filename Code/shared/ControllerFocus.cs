using System.Collections.Generic;
using System.Linq;
using Sandbox;
using Sandbox.UI;

/// <summary>A button the controller can highlight, and where it is on screen.</summary>
public readonly record struct ControllerFocusTarget(Panel Panel, Rect Rect);

/// <summary>
/// Highlights one button at a time and moves between them with the D-pad, and optionally the left stick.
/// The highlighted button gets the <see cref="FocusClass"/> style class, and A clicks it.
/// </summary>
public sealed class ControllerFocus
{
	public const string FocusClass = "controller-focus";

	private readonly ControllerRepeat _repeat = new();
	private Panel _focused;
	private Vector2 _focusPoint;
	private bool _isActive;

	/// <summary>Lists the visible, enabled buttons inside a panel.</summary>
	public static List<ControllerFocusTarget> FindButtons(Panel root)
	{
		return root.Descendants
			.Where(panel => panel is Button { Disabled: false } && panel.IsVisible && panel.Box.Rect.Width > 0f)
			.Select(panel => new ControllerFocusTarget(Panel: panel, Rect: panel.Box.Rect))
			.ToList();
	}

	/// <summary>Call every frame with the buttons that can be used right now.</summary>
	/// <param name="targets">Buttons that can be highlighted.</param>
	/// <param name="initial">Button to highlight first. Defaults to the first target.</param>
	/// <param name="canUseStick">False while the left stick is needed for movement.</param>
	/// <param name="canConfirm">False while A must not click the highlighted button.</param>
	public void Update(
		IReadOnlyList<ControllerFocusTarget> targets,
		Panel initial = null,
		bool canUseStick = true,
		bool canConfirm = true
	)
	{
		if (!ControllerInput.IsActive || targets.Count == 0)
		{
			Clear();
			return;
		}

		var wasActive = _isActive;
		_isActive = true;
		var index = FindFocused(
			targets: targets,
			initial: initial,
			wasActive: wasActive
		);
		var direction = ReadDirection(canUseStick);
		var step = _repeat.Step(direction: direction, now: RealTime.Now);
		// The press that switches to the controller only shows the highlight.
		if (wasActive && step != Vector2.Zero)
		{
			var next = FindNext(
				targets: targets,
				index: index,
				direction: step
			);
			if (next >= 0)
			{
				index = next;
				ScrollIntoView(targets[index].Panel);
			}
		}

		SetFocus(targets[index]);
		if (wasActive && canConfirm && Input.Pressed("MenuConfirm"))
		{
			var click = new MousePanelEvent(
				event_name: "onclick",
				active: _focused,
				button: "mouseleft"
			);
			_focused.CreateEvent(click);
		}
	}

	/// <summary>Moves the highlight to the next or previous of these buttons, wrapping around at the ends.</summary>
	public void Cycle(IReadOnlyList<ControllerFocusTarget> targets, int step)
	{
		if (!_isActive || targets.Count == 0)
		{
			return;
		}

		var panels = targets.Select(target => target.Panel).ToList();
		var next = ControllerNavigation.Cycle(
			index: panels.IndexOf(_focused),
			count: targets.Count,
			step: step
		);
		SetFocus(targets[next]);
	}

	public void Clear()
	{
		_focused?.SetClass(FocusClass, false);
		_focused = null;
		_isActive = false;
	}

	private void SetFocus(ControllerFocusTarget target)
	{
		if (_focused != target.Panel)
		{
			_focused?.SetClass(FocusClass, false);
		}

		_focused = target.Panel;
		_focusPoint = target.Rect.Center;
		// Set every frame because a Razor rebuild can replace the panel's classes.
		_focused.SetClass(FocusClass, true);
	}

	private int FindFocused(
		IReadOnlyList<ControllerFocusTarget> targets,
		Panel initial,
		bool wasActive
	)
	{
		var wanted = wasActive ? _focused : initial;
		for (var i = 0; i < targets.Count; i++)
		{
			if (targets[i].Panel == wanted)
			{
				return i;
			}
		}

		if (!wasActive)
		{
			return 0;
		}

		// The button was removed or disabled, so carry on from the closest one.
		var rects = targets.Select(target => target.Rect).ToList();
		return ControllerNavigation.FindNearest(rects: rects, point: _focusPoint);
	}

	// Looks inside the innermost scrolling area first, so a long list is walked through before leaving it.
	private static int FindNext(
		IReadOnlyList<ControllerFocusTarget> targets,
		int index,
		Vector2 direction
	)
	{
		var current = targets[index];
		var areas = ScrollAreas(current.Panel).Append(null).ToList();
		foreach (var area in areas)
		{
			var candidates = Enumerable.Range(0, targets.Count)
				.Where(i => i != index && (area == null || targets[i].Panel.Ancestors.Contains(area)))
				.ToList();
			var rects = candidates.Select(i => VisibleRect(target: targets[i], area: area)).ToList();
			var currentRect = VisibleRect(target: current, area: area);
			var next = ControllerNavigation.FindNext(
				rects: rects,
				current: currentRect,
				direction: direction
			);
			if (next >= 0)
			{
				return candidates[next];
			}
		}

		return -1;
	}

	private static IEnumerable<Panel> ScrollAreas(Panel panel)
	{
		return panel.Ancestors.Where(ancestor => ancestor.HasScrollX || ancestor.HasScrollY);
	}

	// Buttons scrolled out of view inside a nested area count as sitting at that area's edge.
	private static Rect VisibleRect(ControllerFocusTarget target, Panel area)
	{
		var rect = target.Rect;
		foreach (var nested in ScrollAreas(target.Panel).TakeWhile(ancestor => ancestor != area))
		{
			var bounds = nested.Box.Rect;
			var topLeft = rect.TopLeft.Clamp(bounds.TopLeft, bounds.BottomRight);
			var bottomRight = rect.BottomRight.Clamp(bounds.TopLeft, bounds.BottomRight);
			rect = Rect.FromPoints(topLeft, bottomRight);
		}

		return rect;
	}

	private static void ScrollIntoView(Panel panel)
	{
		foreach (var area in ScrollAreas(panel))
		{
			var bounds = area.Box.Rect;
			var rect = panel.Box.Rect;
			var offset = Vector2.Zero;
			offset.x = System.MathF.Min(0f, rect.Left - bounds.Left) + System.MathF.Max(0f, rect.Right - bounds.Right);
			offset.y = System.MathF.Min(0f, rect.Top - bounds.Top) + System.MathF.Max(0f, rect.Bottom - bounds.Bottom);
			area.ScrollOffset += offset;
		}
	}

	private static Vector2 ReadDirection(bool canUseStick)
	{
		var dpad = Vector2.Zero;
		dpad.x = (Input.Down("MenuRight") ? 1f : 0f) - (Input.Down("MenuLeft") ? 1f : 0f);
		dpad.y = (Input.Down("MenuDown") ? 1f : 0f) - (Input.Down("MenuUp") ? 1f : 0f);
		var input = dpad == Vector2.Zero && canUseStick ? ControllerInput.LeftStick : dpad;
		return ControllerNavigation.ToDirection(input);
	}
}

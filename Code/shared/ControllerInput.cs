using System.Linq;
using Sandbox;

/// <summary>Shared controller state for the lobby and the game.</summary>
public static class ControllerInput
{
	private const float StickMoveThreshold = 0.4f;
	private const float MouseMoveThreshold = 3f;
	// Hiding the mouse can report a jump, which must not count as the player moving it.
	private const float SwitchGraceSeconds = 0.25f;

	private static readonly Game.Overlay Overlay = new();
	private static int _controllerCount;
	private static bool _prefersController;
	private static float _preferredTime;

	/// <summary>
	/// True while prompts and menus should suit a controller. Connecting one is enough; pressing a key, clicking
	/// or moving the mouse switches back until the controller is used again.
	/// </summary>
	public static bool IsInUse => Input.ControllerCount > 0 && (Input.UsingController || _prefersController);

	/// <summary>True while a controller drives the game itself, not an s&amp;box menu on top of it.</summary>
	public static bool IsActive => IsInUse && !IsOverlayOpen;

	/// <summary>Left stick in screen directions: +X is right and +Y is down.</summary>
	public static Vector2 LeftStick => ReadStick(InputAnalog.LeftStickX, InputAnalog.LeftStickY);

	/// <summary>Right stick in screen directions: +X is right and +Y is down.</summary>
	public static Vector2 RightStick => ReadStick(InputAnalog.RightStickX, InputAnalog.RightStickY);

	private static bool IsOverlayOpen => Overlay.IsOpen || Overlay.IsPauseMenuOpen;

	/// <summary>Call every frame. Notices the device being used, then updates the mouse to suit it.</summary>
	public static void Update()
	{
		UpdateDevice();
		// The sticks must not move the mouse, but s&box's own menus need the engine's virtual cursor.
		Input.EnableVirtualCursor = IsOverlayOpen;
		Mouse.Visibility = IsActive ? MouseVisibility.Hidden : MouseVisibility.Visible;
	}

	/// <summary>The virtual cursor setting outlives the scene, so give it back when leaving.</summary>
	public static void ReleaseCursor()
	{
		Input.EnableVirtualCursor = true;
	}

	/// <summary>Gets the controller's picture for an action's button, even before any button has been pressed.</summary>
	public static Texture GetGlyph(string action)
	{
		using var scope = Input.PlayerScope(Input.PlayerIndex.Controller1);
		return Input.GetGlyph(
			name: action,
			size: InputGlyphSize.Medium,
			outline: false
		);
	}

	// The engine only switches on a button press or a stick pushed right or down, so cover the rest here.
	private static void UpdateDevice()
	{
		var wasConnected = Input.ControllerCount > _controllerCount;
		_controllerCount = Input.ControllerCount;
		if (_controllerCount == 0 || Input.UsingController)
		{
			_prefersController = false;
			return;
		}

		var isStickMoved = LeftStick.Length > StickMoveThreshold || RightStick.Length > StickMoveThreshold;
		if (wasConnected || isStickMoved)
		{
			_prefersController = true;
			_preferredTime = RealTime.Now;
			return;
		}

		if (_prefersController && IsKeyboardOrMouseUsed())
		{
			_prefersController = false;
		}
	}

	private static bool IsKeyboardOrMouseUsed()
	{
		var isMouseMoved = Mouse.Delta.Length > MouseMoveThreshold && RealTime.Now > _preferredTime + SwitchGraceSeconds;
		// Only reached while the last button was not a controller's, so any action held here is a key or click.
		return isMouseMoved || Input.ActionNames.Any(action => Input.Down(action));
	}

	private static Vector2 ReadStick(InputAnalog horizontal, InputAnalog vertical)
	{
		// Analog values read as zero until the engine counts the controller as in use, unless asked for by player.
		using var scope = Input.PlayerScope(Input.PlayerIndex.Controller1);
		var x = Input.GetAnalog(horizontal);
		var y = Input.GetAnalog(vertical);
		return new Vector2(x, y);
	}
}

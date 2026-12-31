using System.Linq;
using Sandbox;

/// <summary>Shared controller state for the lobby and the game.</summary>
public static class ControllerInput
{
	private const float StickMoveThreshold = 0.4f;
	// Total pixels the mouse has to travel without a pause, so slow movement counts but a bumped desk does not.
	private const float MouseMoveThreshold = 5f;
	private const float MousePauseSeconds = 0.25f;
	// Hiding the mouse can report a jump, which must not count as the player moving it.
	private const float SwitchGraceSeconds = 0.25f;

	private static readonly Game.Overlay Overlay = new();
	private static int _controllerCount;
	private static bool _isInUse;
	private static bool _wasUsingController;
	private static float _switchTime;
	private static float _mouseTravel;
	private static float _mouseMoveTime;

	/// <summary>
	/// True while prompts and menus should suit a controller. Connecting one is enough; pressing a key, clicking
	/// or moving the mouse switches back until the controller is used again.
	/// </summary>
	public static bool IsInUse => _isInUse && Input.ControllerCount > 0;

	/// <summary>True while a controller drives the game itself, not an s&amp;box menu on top of it.</summary>
	public static bool IsActive => IsInUse && !IsOverlayOpen;

	/// <summary>Left stick in screen directions: +X is right and +Y is down.</summary>
	public static Vector2 LeftStick => ReadStick(InputAnalog.LeftStickX, InputAnalog.LeftStickY);

	/// <summary>Right stick in screen directions: +X is right and +Y is down.</summary>
	public static Vector2 RightStick => ReadStick(InputAnalog.RightStickX, InputAnalog.RightStickY);

	/// <summary>True while an s&amp;box menu, such as its pause menu, is on top of the game.</summary>
	public static bool IsOverlayOpen => Overlay.IsOpen || Overlay.IsPauseMenuOpen;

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

	// The engine ignores mouse movement and sticks pushed left or up, so work out the device in use here.
	private static void UpdateDevice()
	{
		var wasConnected = Input.ControllerCount > _controllerCount;
		_controllerCount = Input.ControllerCount;
		var hasSwitched = Input.UsingController != _wasUsingController;
		_wasUsingController = Input.UsingController;
		var isMouseMoved = UpdateMouseTravel();
		if (_controllerCount == 0)
		{
			_isInUse = false;
			return;
		}

		// Actions do not say which device pressed them, but the engine tracks the device of the last button.
		var isButtonUsed = hasSwitched || Input.ActionNames.Any(action => Input.Pressed(action));
		var isStickMoved = LeftStick.Length > StickMoveThreshold || RightStick.Length > StickMoveThreshold;
		if (wasConnected || isStickMoved || (isButtonUsed && Input.UsingController))
		{
			if (!_isInUse)
			{
				_switchTime = RealTime.Now;
			}

			_isInUse = true;
			return;
		}

		if (isButtonUsed || (isMouseMoved && RealTime.Now > _switchTime + SwitchGraceSeconds))
		{
			_isInUse = false;
		}
	}

	private static bool UpdateMouseTravel()
	{
		var distance = Mouse.Delta.Length;
		if (distance > 0f)
		{
			_mouseTravel += distance;
			_mouseMoveTime = RealTime.Now;
		}
		else if (RealTime.Now > _mouseMoveTime + MousePauseSeconds)
		{
			_mouseTravel = 0f;
		}

		return distance > 0f && _mouseTravel > MouseMoveThreshold;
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

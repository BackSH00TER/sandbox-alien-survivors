using Sandbox;

/// <summary>Shared controller state for the lobby and the game.</summary>
public static class ControllerInput
{
	/// <summary>True while a controller drives the game itself, not an s&amp;box menu on top of it.</summary>
	public static bool IsActive => Input.UsingController && !IsOverlayOpen;

	/// <summary>Left stick in screen directions: +X is right and +Y is down.</summary>
	public static Vector2 LeftStick => ReadStick(InputAnalog.LeftStickX, InputAnalog.LeftStickY);

	/// <summary>Right stick in screen directions: +X is right and +Y is down.</summary>
	public static Vector2 RightStick => ReadStick(InputAnalog.RightStickX, InputAnalog.RightStickY);

	private static readonly Game.Overlay Overlay = new();

	private static bool IsOverlayOpen => Overlay.IsOpen || Overlay.IsPauseMenuOpen;

	/// <summary>
	/// Hides the mouse while a controller is in use and stops the sticks from moving it. s&amp;box's own menus
	/// can only be used with the engine's virtual cursor, so it stays available while one is open.
	/// </summary>
	public static void UpdateCursor()
	{
		Input.EnableVirtualCursor = IsOverlayOpen;
		Mouse.Visibility = IsActive ? MouseVisibility.Hidden : MouseVisibility.Visible;
	}

	/// <summary>The virtual cursor setting outlives the scene, so give it back when leaving.</summary>
	public static void ReleaseCursor()
	{
		Input.EnableVirtualCursor = true;
	}

	private static Vector2 ReadStick(InputAnalog horizontal, InputAnalog vertical)
	{
		var x = Input.GetAnalog(horizontal);
		var y = Input.GetAnalog(vertical);
		return new Vector2(x, y);
	}
}

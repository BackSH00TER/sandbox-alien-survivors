using Sandbox;
using Sandbox.UI;

/// <summary>Shows the picture of the key, mouse button or controller button bound to an action.</summary>
public sealed class GameButtonGlyph : Panel
{
	public string Action { get; set; }

	public override void Tick()
	{
		base.Tick();
		if (string.IsNullOrEmpty(Action))
		{
			return;
		}

		// The device in use can change at any time, so refresh every frame.
		var glyph = ControllerInput.IsInUse ? ControllerInput.GetGlyph(Action) : GetDeviceGlyph();
		Style.SetBackgroundImage(glyph);
	}

	private Texture GetDeviceGlyph()
	{
		return Input.GetGlyph(
			name: Action,
			size: InputGlyphSize.Medium,
			outline: false
		);
	}
}

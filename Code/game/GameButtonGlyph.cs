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

		// The engine picks the device used last, so refresh every frame.
		var glyph = Input.GetGlyph(
			name: Action,
			size: InputGlyphSize.Medium,
			outline: false
		);
		Style.SetBackgroundImage(glyph);
	}
}

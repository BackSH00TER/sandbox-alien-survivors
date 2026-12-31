using Sandbox;
using Sandbox.UI;

/// <summary>Shows the connected controller's picture for the button bound to an action.</summary>
public sealed class ControllerGlyph : Panel
{
	public string Action { get; set; }

	public override void Tick()
	{
		base.Tick();
		if (string.IsNullOrEmpty(Action) || !Input.UsingController)
		{
			return;
		}

		var glyph = Input.GetGlyph(
			name: Action,
			size: InputGlyphSize.Medium,
			outline: false
		);
		Style.SetBackgroundImage(glyph);
	}
}

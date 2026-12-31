using Sandbox;
using Sandbox.UI;

/// <summary>Shows the connected controller's picture for the button bound to an action.</summary>
public sealed class ControllerGlyph : Panel
{
	public string Action { get; set; }

	public override void Tick()
	{
		base.Tick();
		if (string.IsNullOrEmpty(Action) || !ControllerInput.IsInUse)
		{
			return;
		}

		var glyph = ControllerInput.GetGlyph(Action);
		Style.SetBackgroundImage(glyph);
	}
}

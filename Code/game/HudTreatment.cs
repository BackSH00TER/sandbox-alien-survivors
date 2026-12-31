using System;
using Sandbox;

public enum HudTreatmentStyle
{
	Visor,
	Bloom,
	Scanline,
	Depth,
	Neon,
	Hologram
}

/// <summary>Switches the in-game HUD between the looks being compared. Only this player's screen changes.</summary>
public static class HudTreatment
{
	[ConVar("hud_treatment", Help = "HUD look: 0 Visor, 1 Bloom, 2 Scanline, 3 Depth, 4 Neon, 5 Hologram.")]
	public static int Index { get; set; }

	public static HudTreatmentStyle Style => Enum.IsDefined(typeof(HudTreatmentStyle), Index)
		? (HudTreatmentStyle)Index
		: HudTreatmentStyle.Visor;

	public static string CssClass => $"hud-{Style.ToString().ToLowerInvariant()}";
}

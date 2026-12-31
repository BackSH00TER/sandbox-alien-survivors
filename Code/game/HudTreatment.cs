using System;
using Sandbox;

public enum HudTreatmentStyle
{
	Current,
	Visor,
	Arcade,
	Minimal,
	Quarantine,
	Terminal,
	Light,
	Retro,
	Skew,
	Bevel
}

/// <summary>Switches the in-game HUD between the looks being compared. Only this player's screen changes.</summary>
public static class HudTreatment
{
	[ConVar("hud_treatment", Help = "HUD look: 0 Current, 1 Visor, 2 Arcade, 3 Minimal, 4 Quarantine, 5 Terminal, 6 Light, 7 Retro, 8 Skew, 9 Bevel.")]
	public static int Index { get; set; }

	public static HudTreatmentStyle Style => Enum.IsDefined(typeof(HudTreatmentStyle), Index)
		? (HudTreatmentStyle)Index
		: HudTreatmentStyle.Current;

	public static string CssClass => $"hud-{Style.ToString().ToLowerInvariant()}";
}

using System;
using Sandbox;

public enum HudTreatmentStyle
{
	Visor,
	Bloom,
	Scanline,
	Depth,
	Neon,
	Hologram,
	Classic,
	Polished,
	Blend,
	Detailed,
	BlendCorner,
	BlendLevel,
	BlendStrip,
	BlendBanner
}

/// <summary>Switches the in-game HUD between the looks being compared. Only this player's screen changes.</summary>
public static class HudTreatment
{
	[ConVar("hud_treatment", Help = "HUD look: 0 Visor, 1 Bloom, 2 Scanline, 3 Depth, 4 Neon, 5 Hologram, 6 Classic, 7 Polished, 8 Blend, 9 Detailed, 10-13 Blend with a background icon: Corner, Level, Strip, Banner.")]
	public static int Index { get; set; }

	public static HudTreatmentStyle Style => Enum.IsDefined(typeof(HudTreatmentStyle), Index)
		? (HudTreatmentStyle)Index
		: HudTreatmentStyle.Visor;

	public static string CssClass
	{
		get
		{
			var css = $"hud-{Style.ToString().ToLowerInvariant()}";
			if (Style >= HudTreatmentStyle.BlendCorner)
			{
				return $"hud-familiar hud-blend hud-blendicon {css}";
			}

			return Style >= HudTreatmentStyle.Classic ? $"hud-familiar {css}" : css;
		}
	}
}

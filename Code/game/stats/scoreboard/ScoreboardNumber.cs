using System.Globalization;
using Sandbox;
using Sandbox.UI;

/// <summary>A number that counts up from zero when the scoreboard opens.</summary>
public sealed class ScoreboardNumber : Label
{
	private const float CountSeconds = 0.9f;
	private readonly RealTimeSince _sinceCreated = 0f;

	public float Value { get; set; }
	public float Delay { get; set; }

	public static string Format(float value)
	{
		return value.ToString("N0", CultureInfo.InvariantCulture);
	}

	public override void Tick()
	{
		base.Tick();
		var progress = ((_sinceCreated - Delay) / CountSeconds).Clamp(0f, 1f);
		var eased = 1f - System.MathF.Pow(1f - progress, 3f);
		Text = Format(Value * eased);
	}
}

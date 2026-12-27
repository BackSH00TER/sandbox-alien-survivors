using System;
using Sandbox;

/// <summary>
/// Bobs and spins a piece of lobby scenery around its parent's origin.
/// The motion is relative to the parent, so a client that joins mid-bob does not inherit an offset.
/// </summary>
public sealed class LobbyHoverMotion : Component
{
	/// <summary>Distance moved above and below the parent's origin.</summary>
	[Property, Range(0f, 50f)] public float BobHeight { get; set; } = 6f;

	/// <summary>Seconds for one full up and down cycle.</summary>
	[Property, Range(0.5f, 20f)] public float BobPeriod { get; set; } = 5f;

	[Property, Range(-90f, 90f)] public float SpinDegreesPerSecond { get; set; } = 10f;

	protected override void OnUpdate()
	{
		float cycle = Time.Now / BobPeriod * MathF.PI * 2f;
		LocalPosition = Vector3.Up * (MathF.Sin(cycle) * BobHeight);
		LocalRotation = Rotation.FromYaw(Time.Now * SpinDegreesPerSecond);
	}
}

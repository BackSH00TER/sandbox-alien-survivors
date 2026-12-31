using System;
using System.Collections.Generic;
using System.Linq;

public enum GrenadeKind
{
	Frag = 0,
	Sticky = 1
}

public sealed class GrenadeDefinition
{
	public GrenadeKind Id { get; init; }
	public string Name { get; init; }
	public float Damage { get; init; }
	public float BlastRadius { get; init; }
	/// <summary>Seconds between the first impact and the blast.</summary>
	public float FuseSeconds { get; init; }
	public int MaxCarried { get; init; }
	/// <summary>Sticky grenades hold onto the first thing they touch; others bounce.</summary>
	public bool Sticks { get; init; }
	public string ModelPath { get; init; }
	public Color GlowColor { get; init; }
}

public static class GameGrenadeCatalog
{
	public const float ThrowCooldownSeconds = 0.6f;

	public static IReadOnlyList<GrenadeDefinition> All { get; } = Array.AsReadOnly(new[]
	{
		new GrenadeDefinition
		{
			Id = GrenadeKind.Frag,
			Name = "Frag",
			Damage = 100f,
			BlastRadius = 160f,
			FuseSeconds = 0.8f,
			MaxCarried = 4,
			ModelPath = "models/weapons/mod_grenade_frag.vmdl",
			GlowColor = new Color(
				r: 1f,
				g: 0.3f,
				b: 0.05f
			)
		},
		new GrenadeDefinition
		{
			Id = GrenadeKind.Sticky,
			Name = "Sticky",
			Damage = 200f,
			BlastRadius = 110f,
			FuseSeconds = 1.2f,
			MaxCarried = 4,
			Sticks = true,
			ModelPath = "models/weapons/mod_grenade_sticky.vmdl",
			GlowColor = new Color(
				r: 0.2f,
				g: 0.6f,
				b: 1f
			)
		}
	});

	public static GrenadeDefinition Get(GrenadeKind kind)
	{
		var definition = All.FirstOrDefault(grenade => grenade.Id == kind);
		if (definition == null)
		{
			throw new ArgumentOutOfRangeException(nameof(kind), "Grenade kind must have a catalog definition.");
		}

		return definition;
	}

	/// <summary>The kind a throw uses: the selected one, or the other when the selected one has run out.</summary>
	public static GrenadeKind? Usable(GrenadeKind selected, Func<GrenadeKind, int> getCount)
	{
		if (getCount(selected) > 0)
		{
			return selected;
		}

		foreach (var grenade in All)
		{
			if (getCount(grenade.Id) > 0)
			{
				return grenade.Id;
			}
		}

		return null;
	}
}

/// <summary>Thrown grenade motion, kept free of the scene so it can be tested.</summary>
public static class GrenadeFlight
{
	public const float Gravity = 900f;
	public const float MaxThrowDistance = 600f;
	private const float ThrowSpeed = 650f;
	private const float MinimumFlightSeconds = 0.35f;
	private const float BounceSpeedKept = 0.4f;
	private const float RestSpeed = 60f;
	private const float FloorNormalHeight = 0.7f;

	/// <summary>Pulls a target that is too far away back to the longest allowed throw, keeping its height.</summary>
	public static Vector3 ClampTarget(Vector3 origin, Vector3 target)
	{
		var offset = (target - origin).WithZ(0f);
		if (offset.Length <= MaxThrowDistance)
		{
			return target;
		}

		var clamped = origin + offset.Normal * MaxThrowDistance;
		return clamped.WithZ(target.z);
	}

	/// <summary>The velocity that lands on the target when nothing is in the way.</summary>
	public static Vector3 LaunchVelocity(Vector3 origin, Vector3 target)
	{
		var offset = target - origin;
		var seconds = MathF.Max(MinimumFlightSeconds, offset.WithZ(0f).Length / ThrowSpeed);
		return offset / seconds + Vector3.Up * (Gravity * seconds * 0.5f);
	}

	public static Vector3 Step(Vector3 position, ref Vector3 velocity, float seconds)
	{
		var next = position + velocity * seconds + Vector3.Down * (Gravity * seconds * seconds * 0.5f);
		velocity += Vector3.Down * (Gravity * seconds);
		return next;
	}

	/// <summary>Velocity after hitting a surface, or zero once a grenade on the floor is too slow to keep bouncing.</summary>
	public static Vector3 Bounce(Vector3 velocity, Vector3 normal)
	{
		var intoSurface = velocity.Dot(normal);
		if (intoSurface >= 0f)
		{
			return velocity;
		}

		var bounced = (velocity - normal * (intoSurface * 2f)) * BounceSpeedKept;
		var isResting = normal.z >= FloorNormalHeight && bounced.Length < RestSpeed;
		return isResting ? Vector3.Zero : bounced;
	}
}

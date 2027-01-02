using System;

/// <summary>A flake keeps its birth origin until it fades out and respawns.</summary>
public sealed class GameSnowMotion
{
	private const float FallHeight = 500f;
	private const float FallSpeed = 65f;
	private readonly Vector3 _offset;
	private readonly int _index;
	private int _cycle = int.MinValue;
	private Vector3 _origin;

	public float Opacity { get; private set; }

	public GameSnowMotion(Vector3 offset, int index)
	{
		_offset = offset;
		_index = index;
	}

	public Vector3 PositionAt(float age, Vector3 emissionCenter)
	{
		if (!float.IsFinite(age))
		{
			throw new ArgumentOutOfRangeException(nameof(age));
		}

		var distance = age * FallSpeed + _offset.z;
		var cycle = (int)MathF.Floor(distance / FallHeight);
		var fall = distance - cycle * FallHeight;
		var elapsed = fall / FallSpeed;
		var birthAge = age - elapsed;
		if (cycle != _cycle)
		{
			_cycle = cycle;
			_origin = emissionCenter;
		}

		var phase = age * (0.7f + _index % 4 * 0.15f) + _index;
		var displacement = new Vector3(
			x: Wrap(_offset.x + birthAge * 28f) - 700f + elapsed * 28f + MathF.Sin(phase) * 18f,
			y: Wrap(_offset.y + birthAge * 12f) - 700f + elapsed * 12f + MathF.Cos(phase * 0.8f) * 14f,
			z: 520f - fall
		);
		Opacity = Math.Clamp(MathF.Min(fall, FallHeight - fall) / 20f, 0f, 1f);
		return _origin + displacement;
	}

	private static float Wrap(float value)
	{
		return value - MathF.Floor(value / 1400f) * 1400f;
	}
}

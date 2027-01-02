using System;

/// <summary>A raindrop keeps its world-space birth origin until it fades and recycles.</summary>
public sealed class GameRainMotion
{
	private readonly Vector3 _offset;
	private int _cycle = int.MinValue;
	private Vector3 _origin;

	public float Opacity { get; private set; }

	public GameRainMotion(Vector3 offset)
	{
		_offset = offset;
	}

	public Vector3 PositionAt(float age, Vector3 emissionCenter)
	{
		if (!float.IsFinite(age))
		{
			throw new ArgumentOutOfRangeException(nameof(age));
		}

		var distance = age * 720f + _offset.z;
		var cycle = (int)MathF.Floor(distance / 240f);
		var fall = distance - cycle * 240f;
		var elapsed = fall / 720f;
		var birthAge = age - elapsed;
		if (cycle != _cycle)
		{
			_cycle = cycle;
			_origin = emissionCenter;
		}

		var birthX = Wrap(_offset.x + birthAge * 90f);
		var birthY = Wrap(_offset.y + birthAge * 35f);
		var displacement = new Vector3(
			x: birthX - 450f + elapsed * 90f,
			y: birthY - 450f + elapsed * 35f,
			z: 260f - fall
		);
		var edgeDistance = MathF.Min(fall, 240f - fall);
		Opacity = Math.Clamp(
			value: edgeDistance / 10f,
			min: 0f,
			max: 1f
		);
		return _origin + displacement;
	}

	private static float Wrap(float value)
	{
		return value - MathF.Floor(value / 900f) * 900f;
	}
}

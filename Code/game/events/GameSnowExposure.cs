using System;

/// <summary>Rasterizes the topmost static model triangles into a local sky-exposure map.</summary>
public sealed class GameSnowExposure
{
	public const int Resolution = 64;
	public const float Span = 2048f;
	public float[] Heights { get; } = new float[Resolution * Resolution];
	public Vector3 Origin { get; }

	public GameSnowExposure(Vector3 center)
	{
		Origin = center.WithZ(0f) - Vector3.One.WithZ(0f) * (Span / 2f);
		Array.Fill(Heights, -100000f);
	}

	public void AddTriangle(
		Vector3 a,
		Vector3 b,
		Vector3 c
	)
	{
		var denominator = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
		if (MathF.Abs(denominator) < 0.001f)
		{
			return;
		}
		var edgeMinX = MathF.Min(b.x, c.x);
		var edgeMinY = MathF.Min(b.y, c.y);
		var edgeMaxX = MathF.Max(b.x, c.x);
		var edgeMaxY = MathF.Max(b.y, c.y);
		var minX = MathF.Min(a.x, edgeMinX);
		var minY = MathF.Min(a.y, edgeMinY);
		var maxX = MathF.Max(a.x, edgeMaxX);
		var maxY = MathF.Max(a.y, edgeMaxY);
		if (maxX < Origin.x || maxY < Origin.y || minX > Origin.x + Span || minY > Origin.y + Span)
		{
			return;
		}
		var firstX = Math.Clamp(
			value: (int)((minX - Origin.x) / Span * Resolution),
			min: 0,
			max: Resolution - 1
		);
		var firstY = Math.Clamp(
			value: (int)((minY - Origin.y) / Span * Resolution),
			min: 0,
			max: Resolution - 1
		);
		var lastX = Math.Clamp(
			value: (int)((maxX - Origin.x) / Span * Resolution),
			min: 0,
			max: Resolution - 1
		);
		var lastY = Math.Clamp(
			value: (int)((maxY - Origin.y) / Span * Resolution),
			min: 0,
			max: Resolution - 1
		);
		for (var y = firstY; y <= lastY; y++)
		{
			for (var x = firstX; x <= lastX; x++)
			{
				var worldX = Origin.x + (x + 0.5f) * Span / Resolution;
				var worldY = Origin.y + (y + 0.5f) * Span / Resolution;
				var u = ((b.y - c.y) * (worldX - c.x) + (c.x - b.x) * (worldY - c.y)) / denominator;
				var v = ((c.y - a.y) * (worldX - c.x) + (a.x - c.x) * (worldY - c.y)) / denominator;
				var w = 1f - u - v;
				if (u < -0.0001f || v < -0.0001f || w < -0.0001f)
				{
					continue;
				}
				var index = y * Resolution + x;
				Heights[index] = MathF.Max(Heights[index], u * a.z + v * b.z + w * c.z);
			}
		}
	}
}

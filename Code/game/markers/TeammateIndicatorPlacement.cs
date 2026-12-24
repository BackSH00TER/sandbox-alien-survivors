using System;
using Sandbox;

internal readonly record struct TeammateIndicatorPlacement(Vector2 Position, float ArrowAngle);

internal static class TeammateIndicatorLayout
{
	public const float EdgeInset = 48f;

	public static TeammateIndicatorPlacement? Calculate(
		Vector2 screenPosition,
		Vector2 cameraDirection,
		Vector2 viewportSize,
		bool isInFront
	)
	{
		if (!IsFinite(viewportSize) || viewportSize.x <= 0f || viewportSize.y <= 0f)
		{
			return null;
		}

		bool hasProjection = IsFinite(screenPosition);
		if (isInFront && hasProjection
			&& screenPosition.x >= 0f && screenPosition.x <= 1f
			&& screenPosition.y >= 0f && screenPosition.y <= 1f)
		{
			return null;
		}

		// Behind-camera perspective projection is mirrored. Use camera-space right/up instead.
		Vector2 direction = isInFront && hasProjection
			? new Vector2((screenPosition.x - 0.5f) * viewportSize.x, (screenPosition.y - 0.5f) * viewportSize.y)
			: cameraDirection;
		if (!IsFinite(direction))
		{
			return null;
		}

		if (MathF.Abs(direction.x) + MathF.Abs(direction.y) < 0.0001f)
		{
			direction = new Vector2(0f, 1f);
		}

		float inset = MathF.Min(EdgeInset, MathF.Min(viewportSize.x, viewportSize.y) * 0.25f);
		Vector2 halfExtent = new Vector2(viewportSize.x * 0.5f - inset, viewportSize.y * 0.5f - inset);
		float scale = MathF.Max(MathF.Abs(direction.x) / halfExtent.x, MathF.Abs(direction.y) / halfExtent.y);
		Vector2 position = new Vector2(
			0.5f + direction.x / scale / viewportSize.x,
			0.5f + direction.y / scale / viewportSize.y
		);
		float angle = MathF.Atan2(direction.y, direction.x) * 180f / MathF.PI;
		return new TeammateIndicatorPlacement(position, angle);
	}

	private static bool IsFinite(Vector2 value)
	{
		return float.IsFinite(value.x) && float.IsFinite(value.y);
	}
}

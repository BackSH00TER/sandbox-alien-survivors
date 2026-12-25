using System;
using Sandbox;

internal readonly record struct ObjectiveMarkerPlacement(Vector2 Position, float ArrowAngle);

internal static class ObjectiveMarkerLayout
{
	public static ObjectiveMarkerPlacement? Calculate(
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

		float insetX = MathF.Min(64f, viewportSize.x * 0.25f);
		float insetY = MathF.Min(80f, viewportSize.y * 0.25f);
		var inset = new Vector2(insetX, insetY);
		var halfExtent = viewportSize * 0.5f - inset;
		bool hasProjection = IsFinite(screenPosition);
		var offset = (screenPosition - new Vector2(0.5f, 0.5f)) * viewportSize;
		bool isOnScreen = isInFront && hasProjection
			&& MathF.Abs(offset.x) <= halfExtent.x
			&& MathF.Abs(offset.y) <= halfExtent.y;
		if (isOnScreen)
		{
			float gap = MathF.Min(76f, viewportSize.y * 0.15f);
			bool fitsAbove = offset.y - gap >= -halfExtent.y;
			float markerY = offset.y + (fitsAbove ? -gap : gap);
			var position = new Vector2(screenPosition.x, 0.5f + markerY / viewportSize.y);
			return new ObjectiveMarkerPlacement(position, fitsAbove ? 90f : -90f);
		}

		// Behind-camera perspective is mirrored and becomes singular at the camera plane.
		var direction = isInFront && hasProjection ? offset : cameraDirection;
		if (!IsFinite(direction))
		{
			return null;
		}

		if (MathF.Abs(direction.x) + MathF.Abs(direction.y) < 0.0001f)
		{
			direction = new Vector2(0f, 1f);
		}

		float horizontalScale = MathF.Abs(direction.x) / halfExtent.x;
		float verticalScale = MathF.Abs(direction.y) / halfExtent.y;
		float scale = MathF.Max(horizontalScale, verticalScale);
		var edgePosition = new Vector2(
			0.5f + direction.x / scale / viewportSize.x,
			0.5f + direction.y / scale / viewportSize.y
		);
		float angle = MathF.Atan2(direction.y, direction.x) * 180f / MathF.PI;
		return new ObjectiveMarkerPlacement(edgePosition, angle);
	}

	private static bool IsFinite(Vector2 value)
	{
		return float.IsFinite(value.x) && float.IsFinite(value.y);
	}
}

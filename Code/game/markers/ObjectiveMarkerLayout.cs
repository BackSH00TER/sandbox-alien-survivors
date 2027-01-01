using System;
using Sandbox;

internal static class ObjectiveMarkerLayout
{
	// Half of the arrow, label and distance stacked together.
	private const float MarkerHalfHeight = 60f;
	public const float TopInset = ScreenIndicatorLayout.TopHudClearance + MarkerHalfHeight;

	public static ScreenIndicatorPlacement? Calculate(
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
		float topInset = MathF.Min(TopInset, viewportSize.y * 0.25f);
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
			float highestY = topInset - viewportSize.y * 0.5f;
			bool fitsAbove = offset.y - gap >= highestY;
			float markerY = fitsAbove ? offset.y - gap : MathF.Max(offset.y + gap, highestY);
			var position = new Vector2(screenPosition.x, 0.5f + markerY / viewportSize.y);
			return new ScreenIndicatorPlacement(position, fitsAbove ? 90f : -90f);
		}

		var direction = ScreenIndicatorLayout.DirectionToTarget(
			screenPosition: screenPosition,
			cameraDirection: cameraDirection,
			viewportSize: viewportSize,
			isInFront: isInFront
		);
		if (!IsFinite(direction))
		{
			return null;
		}

		if (MathF.Abs(direction.x) + MathF.Abs(direction.y) < 0.0001f)
		{
			direction = new Vector2(0f, 1f);
		}

		return ScreenIndicatorLayout.ClampToEdge(
			direction: direction,
			viewportSize: viewportSize,
			edgeInset: inset,
			topInset: topInset
		);
	}

	private static bool IsFinite(Vector2 value)
	{
		return float.IsFinite(value.x) && float.IsFinite(value.y);
	}
}

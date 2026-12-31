using System;
using Sandbox;

internal readonly record struct ScreenIndicatorPlacement(Vector2 Position, float ArrowAngle);

internal static class ScreenIndicatorLayout
{
	public const float EdgeInset = 48f;

	// Bottom of the event timeline and the boss status line below it, plus a small gap.
	public const float TopHudClearance = 140f;
	private const float IndicatorHalfHeight = 38f;
	public const float TopInset = TopHudClearance + IndicatorHalfHeight;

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

		if (isInFront && IsInsideViewport(screenPosition))
		{
			return null;
		}

		Vector2 direction = DirectionToTarget(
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

		float inset = MathF.Min(EdgeInset, MathF.Min(viewportSize.x, viewportSize.y) * 0.25f);
		return ClampToEdge(
			direction: direction,
			viewportSize: viewportSize,
			edgeInset: new Vector2(inset, inset),
			topInset: MathF.Min(TopInset, viewportSize.y * 0.25f)
		);
	}

	/// <summary>Pixel-space direction from the screen center to a target that may be offscreen or behind the camera.</summary>
	public static Vector2 DirectionToTarget(
		Vector2 screenPosition,
		Vector2 cameraDirection,
		Vector2 viewportSize,
		bool isInFront
	)
	{
		// Behind-camera perspective projection is mirrored. Use camera-space right/up instead.
		if (!isInFront || !IsFinite(screenPosition))
		{
			return cameraDirection;
		}

		// The engine clamps offscreen projections to the viewport edge, which bends their direction.
		bool hasCameraDirection = IsFinite(cameraDirection) && cameraDirection != Vector2.Zero;
		if (hasCameraDirection && !IsInsideViewport(screenPosition))
		{
			return cameraDirection;
		}

		return (screenPosition - new Vector2(0.5f, 0.5f)) * viewportSize;
	}

	public static ScreenIndicatorPlacement? ClampToEdge(
		Vector2 direction,
		Vector2 viewportSize,
		Vector2 edgeInset,
		float minimumScale = 0f,
		float? topInset = null
	)
	{
		float top = topInset ?? edgeInset.y;
		if (!float.IsFinite(top) || top < 0f || top >= viewportSize.y * 0.5f)
		{
			return null;
		}

		if (!IsFinite(direction) || !IsFinite(viewportSize) || !IsFinite(edgeInset)
			|| viewportSize.x <= 0f || viewportSize.y <= 0f
			|| edgeInset.x < 0f || edgeInset.y < 0f
			|| edgeInset.x >= viewportSize.x * 0.5f || edgeInset.y >= viewportSize.y * 0.5f)
		{
			return null;
		}

		Vector2 halfExtent = viewportSize * 0.5f - edgeInset;
		if (direction.y < 0f)
		{
			halfExtent.y = viewportSize.y * 0.5f - top;
		}

		float horizontalScale = MathF.Abs(direction.x) / halfExtent.x;
		float verticalScale = MathF.Abs(direction.y) / halfExtent.y;
		float scale = MathF.Max(horizontalScale, verticalScale);
		if (scale == 0f || scale < minimumScale)
		{
			scale = 1f;
		}

		Vector2 position = new Vector2(
			0.5f + direction.x / scale / viewportSize.x,
			0.5f + direction.y / scale / viewportSize.y
		);
		float angle = MathF.Atan2(direction.y, direction.x) * 180f / MathF.PI;
		return new ScreenIndicatorPlacement(position, angle);
	}

	// Exactly on the edge counts as outside because that is where the engine clamps offscreen projections.
	private static bool IsInsideViewport(Vector2 screenPosition)
	{
		return screenPosition.x > 0f && screenPosition.x < 1f
			&& screenPosition.y > 0f && screenPosition.y < 1f;
	}

	private static bool IsFinite(Vector2 value)
	{
		return float.IsFinite(value.x) && float.IsFinite(value.y);
	}
}

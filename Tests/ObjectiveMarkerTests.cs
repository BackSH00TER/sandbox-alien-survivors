using System;
using Sandbox;

internal static class ObjectiveMarkerTests
{
	public static void Onscreen()
	{
		var viewport = new Vector2(1920f, 1080f);
		var center = Place(
			screen: new Vector2(0.5f, 0.5f),
			direction: Vector2.Zero,
			viewport: viewport
		);
		Near(center.Position.x, 0.5f);
		Near(center.Position.y * viewport.y, 540f - 76f);
		Near(center.ArrowAngle, 90f);

		var nearTop = Place(
			screen: new Vector2(0.5f, 90f / 1080f),
			direction: Vector2.Zero,
			viewport: viewport
		);
		Near(nearTop.Position.y * viewport.y, ObjectiveMarkerLayout.TopInset);
		Near(nearTop.ArrowAngle, -90f);

		var belowTimeline = Place(
			screen: new Vector2(0.5f, 180f / 1080f),
			direction: Vector2.Zero,
			viewport: viewport
		);
		Near(belowTimeline.Position.y * viewport.y, 256f);
		Near(belowTimeline.ArrowAngle, -90f);
	}

	public static void EdgesAndAspect()
	{
		foreach (var viewport in new[]
		{
			new Vector2(1920f, 1080f),
			new Vector2(3440f, 1440f),
			new Vector2(1080f, 1920f),
			new Vector2(640f, 360f),
			new Vector2(160f, 100f)
		})
		{
			foreach (var direction in new[]
			{
				new Vector2(1f, 0f), new Vector2(-1f, 0f),
				new Vector2(0f, 1f), new Vector2(0f, -1f),
				new Vector2(1f, 1f), new Vector2(-1f, 1f),
				new Vector2(1f, -1f), new Vector2(-1f, -1f)
			})
			{
				var screen = new Vector2(0.5f, 0.5f) + direction * 2f;
				var placement = Place(
					screen: screen,
					direction: Vector2.Zero,
					viewport: viewport
				);
				CheckEdge(
					placement: placement,
					pixelDirection: direction * viewport,
					viewport: viewport
				);
			}
		}

		var diagonal = Place(
			screen: new Vector2(1.5f, 1.5f),
			direction: Vector2.Zero,
			viewport: new Vector2(1920f, 1080f)
		);
		float expectedAngle = MathF.Atan2(1080f, 1920f) * 180f / MathF.PI;
		Near(diagonal.ArrowAngle, expectedAngle);
		Check(MathF.Abs(diagonal.ArrowAngle - 45f) > 10f, "Normalized diagonal angles must be corrected for aspect ratio.");
	}

	public static void BehindAndCameraPlane()
	{
		var viewport = new Vector2(1920f, 1080f);
		foreach (var direction in new[]
		{
			new Vector2(100f, 0f), new Vector2(-100f, 0f),
			new Vector2(0f, 100f), new Vector2(0f, -100f),
			new Vector2(100f, -40f)
		})
		{
			var behind = Place(
				screen: new Vector2(float.NaN, float.PositiveInfinity),
				direction: direction,
				viewport: viewport,
				isInFront: false
			);
			CheckEdge(
				placement: behind,
				pixelDirection: direction,
				viewport: viewport
			);
		}

		var directlyBehind = Place(
			screen: new Vector2(0.5f, 0.5f),
			direction: Vector2.Zero,
			viewport: viewport,
			isInFront: false
		);
		Near(directlyBehind.Position.x, 0.5f);
		Near(directlyBehind.Position.y * viewport.y, 1000f);
		Near(directlyBehind.ArrowAngle, 90f);
		var cameraPlane = Place(
			screen: new Vector2(float.PositiveInfinity, 0f),
			direction: new Vector2(1f, 0f),
			viewport: viewport
		);
		Near(cameraPlane.Position.x * viewport.x, 1856f);
		Near(cameraPlane.ArrowAngle, 0f);
	}

	public static void ViewportLifecycle()
	{
		foreach (var viewport in new[]
		{
			Vector2.Zero, new Vector2(-1f, 1080f),
			new Vector2(1920f, 0f), new Vector2(float.NaN, 1080f),
			new Vector2(1920f, float.PositiveInfinity)
		})
		{
			var hidden = ObjectiveMarkerLayout.Calculate(
				screenPosition: Vector2.Zero,
				cameraDirection: Vector2.Zero,
				viewportSize: viewport,
				isInFront: true
			);
			Check(hidden == null, "Unlaid-out or unavailable viewports must not produce invalid CSS.");
		}

		foreach (var viewport in new[] { new Vector2(1920f, 1080f), new Vector2(1080f, 1920f) })
		{
			var placement = Place(
				screen: new Vector2(2f, 1f),
				direction: Vector2.Zero,
				viewport: viewport
			);
			CheckEdge(
				placement: placement,
				pixelDirection: new Vector2(1.5f * viewport.x, 0.5f * viewport.y),
				viewport: viewport
			);
		}
	}

	public static void SharedEdgeLayouts()
	{
		var legacy = ScreenIndicatorLayout.ClampToEdge(
			direction: new Vector2(1f, 0f),
			viewportSize: Vector2.One,
			edgeInset: new Vector2(0.06f, 0.08f),
			minimumScale: 0.0001f
		);
		Check(legacy.HasValue, "The common primitive must support normalized legacy objective edges.");
		Near(legacy.Value.Position.x, 0.94f);
		Near(legacy.Value.Position.y, 0.5f);
		Near(legacy.Value.ArrowAngle, 0f);

		var viewport = new Vector2(1920f, 1080f);
		var onscreenTeammate = ScreenIndicatorLayout.Calculate(
			screenPosition: new Vector2(0.5f, 0.5f),
			cameraDirection: Vector2.Zero,
			viewportSize: viewport,
			isInFront: true
		);
		Check(onscreenTeammate == null, "Reusing the common primitive must not make onscreen teammate arrows visible.");
		var offscreenTeammate = ScreenIndicatorLayout.Calculate(
			screenPosition: new Vector2(2f, 0.5f),
			cameraDirection: Vector2.Zero,
			viewportSize: viewport,
			isInFront: true
		);
		Check(offscreenTeammate.HasValue, "A teammate offscreen must retain the generic indicator layout.");
		Near(offscreenTeammate.Value.Position.x * viewport.x, 1872f);
		Near(offscreenTeammate.Value.ArrowAngle, 0f);
		var boss = Place(
			screen: new Vector2(2f, 0.5f),
			direction: Vector2.Zero,
			viewport: viewport
		);
		Near(boss.Position.x * viewport.x, 1856f);
	}

	private static ScreenIndicatorPlacement Place(
		Vector2 screen,
		Vector2 direction,
		Vector2 viewport,
		bool isInFront = true
	)
	{
		var result = ObjectiveMarkerLayout.Calculate(
			screenPosition: screen,
			cameraDirection: direction,
			viewportSize: viewport,
			isInFront: isInFront
		);
		Check(result.HasValue, "Expected a visible marker.");
		return result.Value;
	}

	private static void CheckEdge(
		ScreenIndicatorPlacement placement,
		Vector2 pixelDirection,
		Vector2 viewport
	)
	{
		var pixelPosition = placement.Position * viewport;
		float insetX = MathF.Min(64f, viewport.x * 0.25f);
		float insetY = MathF.Min(80f, viewport.y * 0.25f);
		Check(pixelPosition.x >= insetX - 0.01f && pixelPosition.x <= viewport.x - insetX + 0.01f, "Marker must stay horizontally inside the safe area.");
		float topInset = MathF.Min(ObjectiveMarkerLayout.TopInset, viewport.y * 0.25f);
		Check(pixelPosition.y >= topInset - 0.01f && pixelPosition.y <= viewport.y - insetY + 0.01f, "Marker must stay vertically inside the safe area.");
		float leftDistance = MathF.Abs(pixelPosition.x - insetX);
		float rightDistance = MathF.Abs(pixelPosition.x - viewport.x + insetX);
		float topDistance = MathF.Abs(pixelPosition.y - topInset);
		float bottomDistance = MathF.Abs(pixelPosition.y - viewport.y + insetY);
		float horizontalEdgeDistance = MathF.Min(leftDistance, rightDistance);
		float verticalEdgeDistance = MathF.Min(topDistance, bottomDistance);
		float edgeDistance = MathF.Min(horizontalEdgeDistance, verticalEdgeDistance);
		Check(edgeDistance < 0.01f, "An offscreen marker must intersect a safe edge within 0.01 logical pixels.");
		float expectedAngle = MathF.Atan2(pixelDirection.y, pixelDirection.x) * 180f / MathF.PI;
		Near(placement.ArrowAngle, expectedAngle);
		var edgeDirection = pixelPosition - viewport * 0.5f;
		float cross = edgeDirection.x * pixelDirection.y - edgeDirection.y * pixelDirection.x;
		float relativeCross = MathF.Abs(cross) / (edgeDirection.Length * pixelDirection.Length);
		Check(relativeCross < 0.00001f, "Edge placement must remain collinear with the target direction.");
	}

	private static void Near(float actual, float expected)
	{
		Check(MathF.Abs(actual - expected) < 0.01f, $"Expected {expected}, got {actual}.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

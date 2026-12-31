using System;
using Sandbox;

internal static class TeammateIndicatorTests
{
	public static void OnScreen()
	{
		foreach (var screenPosition in new[]
		{
			new Vector2(0.5f, 0.5f),
			new Vector2(0.001f, 0.001f),
			new Vector2(0.999f, 0.999f),
			new Vector2(0.999f, 0.001f)
		})
		{
			var placement = ScreenIndicatorLayout.Calculate(
				screenPosition: screenPosition,
				cameraDirection: Vector2.Zero,
				viewportSize: new Vector2(1920f, 1080f),
				isInFront: true
			);
			Check(placement == null, "Visible teammates, including near the viewport edge, must not have edge indicators.");
		}
	}

	public static void ClampedProjection()
	{
		// Measured in game: the engine reports offscreen targets in front of the camera as clamped to the edge.
		var viewport = new Vector2(1280f, 720f);
		foreach (var (screenPosition, cameraDirection) in new[]
		{
			(new Vector2(0.568f, 0f), new Vector2(9f, -100f)),
			(new Vector2(0f, 0.846f), new Vector2(-100f, 8f)),
			(new Vector2(1f, 1f), new Vector2(100f, 20f))
		})
		{
			float expectedAngle = MathF.Atan2(cameraDirection.y, cameraDirection.x) * 180f / MathF.PI;
			var teammate = ScreenIndicatorLayout.Calculate(
				screenPosition: screenPosition,
				cameraDirection: cameraDirection,
				viewportSize: viewport,
				isInFront: true
			);
			Check(teammate.HasValue, "A teammate clamped to the viewport edge is offscreen and needs an indicator.");
			Near(teammate.Value.ArrowAngle, expectedAngle);

			var objective = ObjectiveMarkerLayout.Calculate(
				screenPosition: screenPosition,
				cameraDirection: cameraDirection,
				viewportSize: viewport,
				isInFront: true
			);
			Check(objective.HasValue, "An offscreen objective needs an arrow.");
			Near(objective.Value.ArrowAngle, expectedAngle);
		}
	}

	public static void Edges()
	{
		var viewport = new Vector2(1920f, 1080f);
		var right = Place(new Vector2(2f, 0.5f), viewport);
		Near(right.Position.x, 1f - ScreenIndicatorLayout.EdgeInset / viewport.x);
		Near(right.Position.y, 0.5f);
		Near(right.ArrowAngle, 0f);
		var left = Place(new Vector2(-1f, 0.5f), viewport);
		Near(left.Position.x, ScreenIndicatorLayout.EdgeInset / viewport.x);
		Near(MathF.Abs(left.ArrowAngle), 180f);
		var top = Place(new Vector2(0.5f, -1f), viewport);
		Near(top.Position.y, ScreenIndicatorLayout.TopInset / viewport.y);
		Near(top.ArrowAngle, -90f);
		var bottom = Place(new Vector2(0.5f, 2f), viewport);
		Near(bottom.Position.y, 1f - ScreenIndicatorLayout.EdgeInset / viewport.y);
		Near(bottom.ArrowAngle, 90f);
	}

	public static void AspectRatios()
	{
		foreach (var viewport in new[]
		{
			new Vector2(1920f, 1080f),
			new Vector2(3440f, 1440f),
			new Vector2(1080f, 1920f),
			new Vector2(800f, 800f)
		})
		{
			foreach (var screenPosition in new[]
			{
				new Vector2(2f, 1.5f),
				new Vector2(-1f, 1.5f),
				new Vector2(-1f, -0.5f),
				new Vector2(2f, -0.5f)
			})
			{
				var placement = Place(screenPosition, viewport);
				Vector2 offset = new Vector2(
					(placement.Position.x - 0.5f) * viewport.x,
					(placement.Position.y - 0.5f) * viewport.y
				);
				Vector2 direction = new Vector2(
					(screenPosition.x - 0.5f) * viewport.x,
					(screenPosition.y - 0.5f) * viewport.y
				);
				float angle = MathF.Atan2(direction.y, direction.x) * 180f / MathF.PI;
				Near(placement.ArrowAngle, angle);
				Near(offset.x / offset.y, direction.x / direction.y);
				float horizontalMargin = MathF.Min(placement.Position.x, 1f - placement.Position.x) * viewport.x;
				float topMargin = placement.Position.y * viewport.y - ScreenIndicatorLayout.TopInset + ScreenIndicatorLayout.EdgeInset;
				float bottomMargin = (1f - placement.Position.y) * viewport.y;
				float verticalMargin = MathF.Min(topMargin, bottomMargin);
				Check(horizontalMargin >= ScreenIndicatorLayout.EdgeInset - 0.001f, "Avatar and arrow must fit horizontally.");
				Check(verticalMargin >= ScreenIndicatorLayout.EdgeInset - 0.001f, "Avatar and arrow must fit vertically.");
				Near(MathF.Min(horizontalMargin, verticalMargin), ScreenIndicatorLayout.EdgeInset);
			}
		}
	}

	public static void BehindCamera()
	{
		var viewport = new Vector2(1920f, 1080f);
		var placement = ScreenIndicatorLayout.Calculate(
			screenPosition: new Vector2(-10f, 0.5f),
			cameraDirection: new Vector2(20f, 0f),
			viewportSize: viewport,
			isInFront: false
		);
		Check(placement.HasValue, "Behind-camera teammates must still have an indicator.");
		Near(placement.Value.Position.x, 1f - ScreenIndicatorLayout.EdgeInset / viewport.x);
		Near(placement.Value.ArrowAngle, 0f);

		var directlyBehind = ScreenIndicatorLayout.Calculate(
			screenPosition: new Vector2(0.5f, 0.5f),
			cameraDirection: Vector2.Zero,
			viewportSize: viewport,
			isInFront: false
		);
		Check(directlyBehind.HasValue, "A directly behind teammate needs a stable fallback.");
		Near(directlyBehind.Value.Position.y, 1f - ScreenIndicatorLayout.EdgeInset / viewport.y);
		Near(directlyBehind.Value.ArrowAngle, 90f);

		var cameraPlane = ScreenIndicatorLayout.Calculate(
			screenPosition: new Vector2(float.NaN, float.PositiveInfinity),
			cameraDirection: new Vector2(0f, -10f),
			viewportSize: viewport,
			isInFront: false
		);
		Check(cameraPlane.HasValue, "A camera-plane target must not depend on singular perspective projection.");
		Near(cameraPlane.Value.ArrowAngle, -90f);

		var nearlyCenteredBehind = ScreenIndicatorLayout.Calculate(
			screenPosition: Vector2.Zero,
			cameraDirection: new Vector2(0.001f, 0f),
			viewportSize: viewport,
			isInFront: false
		);
		Check(nearlyCenteredBehind.HasValue, "Small camera-space offsets must still reach the edge.");
		Near(nearlyCenteredBehind.Value.Position.x, 1f - ScreenIndicatorLayout.EdgeInset / viewport.x);
	}

	public static void InvalidAndResize()
	{
		foreach (var viewport in new[]
		{
			Vector2.Zero,
			new Vector2(-1f, 100f),
			new Vector2(100f, 0f),
			new Vector2(float.NaN, 100f),
			new Vector2(100f, float.PositiveInfinity)
		})
		{
			var placement = ScreenIndicatorLayout.Calculate(
				screenPosition: new Vector2(2f, 0.5f),
				cameraDirection: Vector2.Zero,
				viewportSize: viewport,
				isInFront: true
			);
			Check(placement == null, "Invalid or minimized viewports must not produce invalid CSS coordinates.");
		}

		var invalidDirection = ScreenIndicatorLayout.Calculate(
			screenPosition: Vector2.Zero,
			cameraDirection: new Vector2(float.NaN, 0f),
			viewportSize: new Vector2(1920f, 1080f),
			isInFront: false
		);
		Check(invalidDirection == null, "Invalid camera-space coordinates must not produce a marker.");
		var tiny = Place(new Vector2(2f, 0.5f), new Vector2(64f, 64f));
		Near(tiny.Position.x, 0.75f);
		var resized = Place(new Vector2(2f, 0.5f), new Vector2(1280f, 720f));
		Near(resized.Position.x, 1f - ScreenIndicatorLayout.EdgeInset / 1280f);
	}

	public static void SharedObjectiveEdges()
	{
		foreach (var direction in new[]
		{
			new Vector2(2f, 0f),
			new Vector2(-2f, 0f),
			new Vector2(0f, 2f),
			new Vector2(0f, -2f),
			new Vector2(2f, 1f),
			new Vector2(-2f, -1f),
			new Vector2(0.46f, 0.1f),
			new Vector2(0.000001f, -0.000001f),
			Vector2.Zero
		})
		{
			var placement = ScreenIndicatorLayout.ClampToEdge(
				direction: direction,
				viewportSize: Vector2.One,
				edgeInset: new Vector2(0.06f, 0.08f),
				minimumScale: 0.0001f
			);
			Check(placement.HasValue, "Existing objective markers must use the shared edge layout.");
			float legacyScale = MathF.Max(MathF.Abs(direction.x) / 0.44f, MathF.Abs(direction.y) / 0.42f);
			if (legacyScale < 0.0001f)
			{
				legacyScale = 1f;
			}

			Near(placement.Value.Position.x, 0.5f + direction.x / legacyScale);
			Near(placement.Value.Position.y, 0.5f + direction.y / legacyScale);
			float expectedAngle = MathF.Atan2(direction.y, direction.x) * 180f / MathF.PI;
			Near(placement.Value.ArrowAngle, expectedAngle);
		}

		foreach (var invalidInset in new[]
		{
			new Vector2(-1f, 0f),
			new Vector2(0.5f, 0f),
			new Vector2(0f, 0.5f),
			new Vector2(float.NaN, 0f)
		})
		{
			var placement = ScreenIndicatorLayout.ClampToEdge(
				direction: new Vector2(1f, 0f),
				viewportSize: Vector2.One,
				edgeInset: invalidInset
			);
			Check(placement == null, "Invalid edge bounds must not produce CSS coordinates.");
		}
	}

	private static ScreenIndicatorPlacement Place(Vector2 screenPosition, Vector2 viewport)
	{
		var placement = ScreenIndicatorLayout.Calculate(
			screenPosition: screenPosition,
			cameraDirection: Vector2.Zero,
			viewportSize: viewport,
			isInFront: true
		);
		Check(placement.HasValue, "An offscreen teammate must have a placement.");
		return placement.Value;
	}

	private static void Near(float actual, float expected)
	{
		Check(MathF.Abs(actual - expected) < 0.001f, $"Expected {expected}, got {actual}.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

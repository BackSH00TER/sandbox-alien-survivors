using System;
using Sandbox;

/// <summary>A one-shot local splash ring, dispatched only by the host's accepted bullet impact.</summary>
public sealed class GameSplashVisual : Component
{
	private const float Lifetime = 0.4f;
	private const int Segments = 48;
	private float _startedAt;
	private LineRenderer _ring;
	private PointLight _light;

	public static void Spawn(Scene scene, Vector3 position)
	{
		if (!scene.IsValid() || !position.IsFinite)
		{
			Log.Error("Splash visuals require a valid scene and finite impact position.");
			return;
		}

		var root = scene.CreateObject();
		root.Name = "Splash Impact";
		root.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		root.WorldPosition = position + Vector3.Up * 4f;
		var visual = root.AddComponent<GameSplashVisual>();
		visual._startedAt = Time.Now;
		visual._ring = root.AddComponent<LineRenderer>();
		visual._ring.UseVectorPoints = true;
		visual._ring.VectorPoints = new List<Vector3>();
		for (var index = 0; index <= Segments; index++)
		{
			visual._ring.VectorPoints.Add(root.WorldPosition);
		}

		visual._ring.Lighting = false;
		visual._ring.CastShadows = false;
		visual._ring.Opaque = false;
		visual._ring.Additive = true;
		visual._light = root.AddComponent<PointLight>();
		visual._light.Radius = GameShotModifiers.SplashRadius;
		visual._light.Shadows = false;
		visual.UpdateRing(progress: 0f);
	}

	protected override void OnUpdate()
	{
		var manager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		var age = Time.Now - _startedAt;
		if (age >= Lifetime || (manager.IsValid() && manager.State != GameState.InProgress))
		{
			GameObject.Destroy();
			return;
		}

		UpdateRing(progress: (age / Lifetime).Clamp(0f, 1f));
	}

	private void UpdateRing(float progress)
	{
		var color = new Color(
			r: 0.1f,
			g: 0.55f,
			b: 1f
		);
		var alpha = 1f - progress;
		_ring.Color = color.WithAlpha(alpha);
		_ring.Width = 10f * alpha;
		_light.LightColor = color * (3f * alpha);
		var radius = GameShotModifiers.SplashRadius * (0.15f + 0.85f * progress);
		for (var index = 0; index <= Segments; index++)
		{
			var angle = index * (MathF.PI * 2f / Segments);
			var offset = new Vector3(
				x: MathF.Cos(angle),
				y: MathF.Sin(angle),
				z: 0f
			);
			_ring.VectorPoints[index] = WorldPosition + offset * radius;
		}
	}
}

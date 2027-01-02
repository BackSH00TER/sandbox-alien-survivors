using Sandbox;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Reversible snow or wet sheen on static map surfaces, masked by a local sky-exposure height map.</summary>
public sealed class GameWeatherSurface : Component
{
	private const int TrianglesPerFrame = 1024;
	private readonly List<ModelRenderer> _overlays = new();
	private readonly List<(ModelRenderer Renderer, Vertex[] Vertices, uint[] Indices)> _geometry = new();
	private GameSnowExposure _buildingExposure;
	private Texture _exposure;
	private Material _material;
	private Vector3 _origin;
	private int _nextMesh;
	private int _nextIndex;
	private bool _ready;
	private float _amount;

	public void UpdateCoverage(Vector3 center, float amount)
	{
		_amount = amount;
		if (_material == null)
		{
			return;
		}
		var regionCenter = _origin + Vector3.One.WithZ(0f) * (GameSnowExposure.Span / 2f);
		var needsRefresh = !_ready || (center.WithZ(0f) - regionCenter).Length > GameSnowExposure.Span / 4f;
		if (_buildingExposure == null && needsRefresh)
		{
			_buildingExposure = new GameSnowExposure(center);
			_nextMesh = 0;
			_nextIndex = 0;
		}

		if (_buildingExposure == null)
		{
			return;
		}

		var remaining = TrianglesPerFrame;
		while (_nextMesh < _geometry.Count && remaining > 0)
		{
			var mesh = _geometry[_nextMesh];
			if (!mesh.Renderer.IsValid() || _nextIndex + 2 >= mesh.Indices.Length)
			{
				_nextMesh++;
				_nextIndex = 0;
				continue;
			}
			var transform = mesh.Renderer.WorldTransform;
			var a = transform.PointToWorld(mesh.Vertices[mesh.Indices[_nextIndex]].Position);
			var b = transform.PointToWorld(mesh.Vertices[mesh.Indices[_nextIndex + 1]].Position);
			var c = transform.PointToWorld(mesh.Vertices[mesh.Indices[_nextIndex + 2]].Position);
			_buildingExposure.AddTriangle(
				a: a,
				b: b,
				c: c
			);
			_nextIndex += 3;
			remaining--;
		}

		if (_nextMesh == _geometry.Count)
		{
			if (_exposure == null)
			{
				_exposure = Texture.Create(
					width: GameSnowExposure.Resolution,
					height: GameSnowExposure.Resolution,
					format: ImageFormat.R32F
				).WithData<float>(_buildingExposure.Heights).Finish();
			}
			else
			{
				_exposure.Update<float>(_buildingExposure.Heights);
			}
			_origin = _buildingExposure.Origin;
			_ready = true;
			_buildingExposure = null;
		}
	}

	protected override void OnEnabled()
	{
		var state = GetComponentInParent<GameWeatherState>();
		if (!state.IsValid() || (state.Kind != GameEventKind.Rain && state.Kind != GameEventKind.Snow))
		{
			throw new InvalidOperationException("Weather surfaces require a rain or snow state.");
		}
		var wet = state.Kind == GameEventKind.Rain;
		var shaderPath = wet ? "shaders/weather_wet.shader" : "shaders/weather_snow.shader";
		var shader = Shader.Load(shaderPath);
		if (shader is null)
		{
			throw new InvalidOperationException($"Cannot load weather surface shader '{shaderPath}'.");
		}
		_material = Material.Create("weather_surface", shader);
		var models = new Dictionary<Model, (Vertex[] Vertices, uint[] Indices)>();
		var renderers = Scene.GetAllComponents<ModelRenderer>().ToArray();
		foreach (var renderer in renderers)
		{
			var path = renderer.Model?.ResourcePath;
			if (path == null || renderer is SkinnedModelRenderer || renderer.GetComponentInParent<GameEntity>().IsValid()
				|| renderer.GetComponentInParent<GameWeatherState>(includeDisabled: true).IsValid()
				|| !(path == "models/dev/plane.vmdl" || path.StartsWith("models/suburbs/", StringComparison.Ordinal)))
			{
				continue;
			}
			if (!models.TryGetValue(renderer.Model, out var mesh))
			{
				var vertices = renderer.Model.GetVertices();
				var indices = renderer.Model.GetIndices();
				if (vertices.Length == 0 || indices.Length == 0)
				{
					Log.Error($"Cannot read weather exposure geometry for '{path}'.");
				}
				mesh = (vertices, indices);
				models.Add(renderer.Model, mesh);
			}
			_geometry.Add((renderer, mesh.Vertices, mesh.Indices));
			if (!(path == "models/dev/plane.vmdl" || path.StartsWith("models/suburbs/mod_suburbs_street_", StringComparison.Ordinal)
				|| path.StartsWith("models/suburbs/mod_suburbs_house_", StringComparison.Ordinal)
				|| path == "models/suburbs/mod_suburbs_driveway.vmdl" || path == "models/suburbs/mod_suburbs_path.vmdl"
				|| path == "models/suburbs/mod_suburbs_manhole.vmdl"))
			{
				continue;
			}
			var overlayObject = new GameObject(
				parent: GameObject,
				enabled: true,
				name: wet ? "Wet Surface" : "Snow Surface"
			);
			overlayObject.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
			overlayObject.WorldTransform = renderer.WorldTransform;
			var overlay = overlayObject.AddComponent<ModelRenderer>();
			overlay.Model = renderer.Model;
			overlay.MaterialOverride = _material;
			overlay.RenderType = ModelRenderer.ShadowRenderType.Off;
			var groundSurface = path == "models/dev/plane.vmdl"
				|| path.StartsWith("models/suburbs/mod_suburbs_street_", StringComparison.Ordinal)
				|| path == "models/suburbs/mod_suburbs_driveway.vmdl"
				|| path == "models/suburbs/mod_suburbs_path.vmdl";
			overlay.Attributes.Set("SurfacePuddles", wet && groundSurface ? 1f : 0f);
			overlay.Enabled = false;
			_overlays.Add(overlay);
		}
		if (_overlays.Count == 0)
		{
			Log.Warning("Weather coverage has no supported static map models in this scene.");
		}
	}

	protected override void OnPreRender()
	{
		if (_material == null)
		{
			return;
		}
		var region = new Vector4(
			x: _origin.x,
			y: _origin.y,
			z: GameSnowExposure.Span,
			w: GameSnowExposure.Resolution
		);
		foreach (var overlay in _overlays)
		{
			if (!overlay.IsValid())
			{
				continue;
			}
			overlay.Enabled = _ready && _amount > 0.001f;
			if (overlay.Enabled)
			{
				overlay.Attributes.Set("SurfaceAmount", _amount);
				overlay.Attributes.Set("SurfaceRegion", region);
				overlay.Attributes.Set("SurfaceExposure", _exposure);
			}
		}
	}

	protected override void OnDisabled()
	{
		Cleanup();
	}

	protected override void OnDestroy()
	{
		Cleanup();
	}

	private void Cleanup()
	{
		foreach (var overlay in _overlays)
		{
			if (overlay.IsValid())
			{
				overlay.GameObject.Destroy();
			}
		}
		_overlays.Clear();
		_geometry.Clear();
		_exposure?.Dispose();
		_exposure = null;
		_material = null;
		_ready = false;
		_buildingExposure = null;
	}
}

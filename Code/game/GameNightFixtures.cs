using Sandbox;
using System;
using System.Collections.Generic;

/// <summary>Local, bounded illumination for the existing suburb fixtures.</summary>
internal sealed class GameNightFixtures
{
	internal const int LightBudget = 40;
	private readonly List<PointLight> _lights = new();
	private bool _initialized;

	internal void Update(Scene scene, float night)
	{
		if (!_initialized)
		{
			Initialize(scene);
		}

		foreach (var light in _lights)
		{
			if (!light.IsValid())
			{
				continue;
			}

			light.Intensity = 4f * night;
			light.Enabled = night > 0f;
		}
	}

	private void Initialize(Scene scene)
	{
		_initialized = true;
		var fixtures = new HashSet<GameObject>();
		foreach (var renderer in scene.GetAllComponents<ModelRenderer>())
		{
			var path = renderer.Model?.ResourcePath;
			if (path == null || renderer is SkinnedModelRenderer
				|| renderer.GetComponentInParent<GameEntity>().IsValid()
				|| renderer.GetComponentInParent<GameWeatherState>(includeDisabled: true).IsValid())
			{
				continue;
			}

			var lamp = path == "models/suburbs/mod_suburbs_streetlamp.vmdl";
			var house = path.StartsWith("models/suburbs/mod_suburbs_house_", StringComparison.Ordinal);
			if ((!lamp && !house) || !fixtures.Add(renderer.GameObject))
			{
				continue;
			}

			if (_lights.Count == LightBudget)
			{
				Log.Warning($"Night fixture lighting reached its {LightBudget}-light budget; remaining fixtures are not illuminated.");
				break;
			}

			var lightObject = new GameObject(
				parent: renderer.GameObject,
				enabled: false,
				name: "Night fixture light"
			);
			lightObject.NetworkMode = NetworkMode.Never;
			lightObject.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
			// The lamp bulb matches the existing lobby fixture; porches sit outside the front wall.
			var bounds = renderer.Model.Bounds;
			lightObject.LocalPosition = lamp
				? new Vector3(
					x: 0f,
					y: 62f,
					z: 200f
				)
				: new Vector3(
					x: bounds.Mins.x - 12f,
					y: bounds.Center.y,
					z: 45f
				);
			lightObject.WorldScale = Vector3.One;
			var light = lightObject.AddComponent<PointLight>();
			light.Shadows = false;
			light.Radius = lamp ? 340f : 220f;
			light.LightColor = new Color(
				r: 1f,
				g: 0.74f,
				b: 0.42f
			);
			light.Intensity = 0f;
			light.Enabled = false;
			lightObject.Enabled = true;
			_lights.Add(light);
		}

		if (_lights.Count == 0)
		{
			Log.Warning("Night fixture lighting found no supported suburb lamps or houses.");
		}
	}

	internal void Restore()
	{
		foreach (var light in _lights)
		{
			if (light.IsValid())
			{
				light.Intensity = 0f;
				light.Enabled = false;
			}
		}
	}

	internal void Destroy()
	{
		foreach (var light in _lights)
		{
			if (light.IsValid())
			{
				light.GameObject.Destroy();
			}
		}

		_lights.Clear();
		_initialized = false;
	}
}

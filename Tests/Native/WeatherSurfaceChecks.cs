if (!Game.IsPlaying || !Networking.IsHost)
{
	throw new InvalidOperationException("Run weather surface checks in an isolated host play session.");
}
var scene = Game.ActiveScene;
if (scene.Name != "Trello165 Weather Surfaces")
{
	throw new InvalidOperationException("Rename only the isolated runtime scene to Trello165 Weather Surfaces.");
}
var manager = scene.GetAllComponents<GameManager>().Single();
manager.ShouldEndWhenAllDead = false;
manager.Round.State = GameState.InProgress;
foreach (var spawner in scene.GetAllComponents<GameEnemySpawner>())
{
	spawner.Enabled = false;
}
var originalRenderers = scene.GetAllComponents<ModelRenderer>()
	.Where(renderer => !renderer.GetComponentInParent<GameWeatherState>().IsValid()).ToArray();
var originalMaterials = originalRenderers.Select(renderer => renderer.MaterialOverride).ToArray();
var weather = manager.GameObject.GetOrAddComponent<GameWeather>();
foreach (var fog in scene.GetAllComponents<GameFogState>())
{
	fog.WeatherActive = false;
}
var previous = manager.GetComponentInChildren<GameWeatherState>();
if (previous.IsValid())
{
	previous.WeatherActive = false;
	await Task.Delay(100);
}
if (!weather.TryStart(GameEventKind.Rain))
{
	throw new InvalidOperationException("Rain could not start for wet terrain checks.");
}
var state = manager.GetComponentInChildren<GameWeatherState>();
GameWeatherSurface surface = null;
for (var attempt = 0; attempt < 200; attempt++)
{
	surface = state.GetComponentInChildren<GameWeatherSurface>();
	if (surface.IsValid() && (bool)ReadField(surface, "_ready"))
	{
		break;
	}
	await Task.Delay(100);
}
if (!surface.IsValid() || !(bool)ReadField(surface, "_ready"))
{
	throw new InvalidOperationException("Wet-surface exposure did not finish building.");
}
var samples = new System.Collections.Generic.List<object>();
foreach (var age in new[] { 20f, 60f, 82.5f })
{
	state.WeatherClock = age;
	await Task.Delay(100);
	var amount = (float)ReadField(surface, "_amount");
	var expected = GameWeatherEnvelope.WetnessAt(state.WeatherClock);
	var overlays = surface.GetComponentsInChildren<ModelRenderer>()
		.Where(renderer => renderer.GameObject.Name == "Wet Surface").ToArray();
	if (MathF.Abs(amount - expected) > 0.02f || overlays.Length == 0 || !overlays.Any(renderer => renderer.Active))
	{
		throw new InvalidOperationException($"Wet terrain did not follow accumulated wetness at age {age}.");
	}
	if (surface.GetComponentsInChildren<Collider>().Any())
	{
		throw new InvalidOperationException("Wet terrain must not add collision.");
	}
	var puddles = state.GetComponentsInChildren<ModelRenderer>().Count(renderer => renderer.GameObject.Name == "Rain Puddle");
	if (puddles == 0)
	{
		throw new InvalidOperationException("Wet terrain must preserve existing rain puddles.");
	}
	samples.Add(new { Age = age, Amount = amount, Overlays = overlays.Length, Puddles = puddles });
}
state.WeatherClock = 90f;
await Task.Delay(100);
if (state.WeatherActive || surface.IsValid() || state.GetComponentsInChildren<ModelRenderer>().Any())
{
	throw new InvalidOperationException("Rain expiry did not remove wet surfaces and puddles.");
}
if (!weather.TryStart(GameEventKind.Snow))
{
	throw new InvalidOperationException("Snow could not restart after wet terrain expiry.");
}
state = manager.GetComponentInChildren<GameWeatherState>();
state.WeatherClock = 60f;
for (var attempt = 0; attempt < 200; attempt++)
{
	surface = state.GetComponentInChildren<GameWeatherSurface>();
	if (surface.IsValid() && (bool)ReadField(surface, "_ready"))
	{
		break;
	}
	await Task.Delay(100);
}
if (!surface.IsValid() || !(bool)ReadField(surface, "_ready")
	|| !surface.GetComponentsInChildren<ModelRenderer>().Any(renderer => renderer.Active && renderer.GameObject.Name == "Snow Surface"))
{
	throw new InvalidOperationException("Shared surface rendering did not preserve snow coverage.");
}
manager.Round.State = GameState.Ended;
await Task.Delay(100);
if (surface.IsValid() || state.WeatherActive || state.GetComponentsInChildren<ModelRenderer>().Any())
{
	throw new InvalidOperationException("Round end did not clean up weather surfaces.");
}
for (var index = 0; index < originalRenderers.Length; index++)
{
	if (originalRenderers[index].IsValid() && originalRenderers[index].MaterialOverride != originalMaterials[index])
	{
		throw new InvalidOperationException("Weather modified an original map material.");
	}
}
return new { Samples = samples, RainExpiryCleared = true, SnowRestarted = true, RoundEndCleared = true, OriginalMaterialsPreserved = true };

static object ReadField(GameWeatherSurface surface, string name)
{
	var field = typeof(GameWeatherSurface).GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
	if (field == null)
	{
		throw new InvalidOperationException($"Missing weather surface field {name}.");
	}
	return field.GetValue(surface);
}

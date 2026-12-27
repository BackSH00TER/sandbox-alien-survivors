using Sandbox;

/// <summary>Local-only cone of light under an unseen UFO, shown while it lowers an enemy to the ground.</summary>
public sealed class TractorBeamVisual : Component
{
	private const string ModelPath = "models/ufo/mod_tractor_beam.vmdl";
	private const float ModelHeight = 100f;
	private const float ModelDiameter = 100f;
	private const float GroundClearance = 6f;
	private const float FadeInPortion = 0.12f;
	private const float FadeOutPortion = 0.15f;

	private ModelRenderer _renderer;
	private float _strength;

	public static TractorBeamVisual Create(
		Scene scene,
		float height,
		float diameter
	)
	{
		using var sceneScope = scene.Push();
		var beamObject = new GameObject(enabled: true, name: "Tractor Beam");
		beamObject.NetworkMode = NetworkMode.Never;
		beamObject.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		beamObject.WorldScale = new Vector3(
			x: diameter / ModelDiameter,
			y: diameter / ModelDiameter,
			z: height / ModelHeight
		);
		return beamObject.AddComponent<TractorBeamVisual>();
	}

	/// <summary>Places the beam and fades it in and out over a descent, where progress runs from 0 to 1.</summary>
	public void Refresh(Vector3 groundPosition, float progress)
	{
		WorldPosition = groundPosition + Vector3.Up * GroundClearance;
		var fadeIn = progress / FadeInPortion;
		var fadeOut = (1f - progress) / FadeOutPortion;
		_strength = System.MathF.Min(fadeIn, fadeOut).Clamp(0f, 1f);
	}

	protected override void OnStart()
	{
		_renderer = GameObject.AddComponent<ModelRenderer>();
		_renderer.Model = Model.Load(ModelPath);
		_renderer.RenderType = ModelRenderer.ShadowRenderType.Off;
	}

	protected override void OnPreRender()
	{
		var sceneObject = _renderer?.SceneObject;
		if (sceneObject.IsValid())
		{
			sceneObject.Attributes.Set("BeamStrength", _strength);
		}
	}
}

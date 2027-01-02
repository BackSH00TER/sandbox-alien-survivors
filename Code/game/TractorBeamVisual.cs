using Sandbox;

/// <summary>Local-only UFO that flies in, lowers an enemy down its cone of light, then leaves.</summary>
public sealed class TractorBeamVisual : Component
{
	private const string BeamModelPath = "models/ufo/mod_tractor_beam.vmdl";
	private const string ShipModelPath = "models/ufo/mod_ufo_blue.vmdl";
	private const float BeamModelHeight = 100f;
	private const float BeamModelDiameter = 100f;
	private const float ShipModelDiameter = 410f;
	// Narrower than the beam, because the gameplay camera is not far above the ship and has to see past it.
	private const float ShipToBeamDiameter = 0.33f;
	private const float GroundClearance = 6f;
	private const float ArrivePortion = 0.12f;
	private const float FadeOutPortion = 0.15f;
	private const float DepartSeconds = 0.6f;
	private const float ArriveHeight = 120f;
	private const float DepartHeight = 450f;
	private const float SpinDegreesPerSecond = 90f;
	private const float BobHeight = 5f;
	private const float BobSpeed = 4f;
	// How far a ship's edge must stay from the middle of the view, in degrees.
	private const float PlayerClearance = 4f;
	private const float ClearViewSpeed = 8f;

	private float _height;
	private float _diameter;
	private float _progress;
	private bool _keepShip;
	private bool _keepBeam;
	private bool _isDeparting;
	private float _departStartTime;
	private float _visibility = 1f;
	private ModelRenderer _beam;
	private ModelRenderer _ship;

	public static TractorBeamVisual Create(
		Scene scene,
		float height,
		float diameter
	)
	{
		using var sceneScope = scene.Push();
		var rootObject = new GameObject(enabled: true, name: "Tractor Beam");
		rootObject.NetworkMode = NetworkMode.Never;
		rootObject.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		var visual = rootObject.AddComponent<TractorBeamVisual>();
		visual._height = height;
		visual._diameter = diameter;
		return visual;
	}

	/// <summary>Places the UFO and beam over a descent, where progress runs from 0 to 1.</summary>
	public void Refresh(
		Vector3 groundPosition,
		float progress,
		bool keepShip = false,
		bool keepBeam = false
	)
	{
		WorldPosition = groundPosition + Vector3.Up * GroundClearance;
		_progress = progress;
		_keepShip = keepShip;
		_keepBeam = keepBeam;
	}

	/// <summary>Sends the UFO away. The visual removes itself once it is gone.</summary>
	public void Depart()
	{
		_isDeparting = true;
		_departStartTime = Time.Now;
	}

	protected override void OnStart()
	{
		_beam = AddModel(name: "Beam", modelPath: BeamModelPath);
		_beam.RenderType = ModelRenderer.ShadowRenderType.Off;
		_beam.LocalScale = new Vector3(
			x: _diameter / BeamModelDiameter,
			y: _diameter / BeamModelDiameter,
			z: _height / BeamModelHeight
		);
		_ship = AddModel(name: "Ship", modelPath: ShipModelPath);
		UpdateShip();
	}

	protected override void OnUpdate()
	{
		if (_isDeparting && Time.Now - _departStartTime >= DepartSeconds)
		{
			GameObject.Destroy();
			return;
		}

		UpdateShip();
	}

	protected override void OnPreRender()
	{
		var sceneObject = _beam?.SceneObject;
		if (!sceneObject.IsValid())
		{
			return;
		}

		var fadeIn = _progress / ArrivePortion;
		var fadeOut = (1f - _progress) / FadeOutPortion;
		var strength = System.MathF.Min(fadeIn, fadeOut).Clamp(0f, 1f);
		if (_keepBeam)
		{
			strength = 1f;
		}
		if (_isDeparting)
		{
			strength = 0f;
		}
		sceneObject.Attributes.Set("BeamStrength", strength);
	}

	private void UpdateShip()
	{
		var arrival = _keepShip ? 1f : (_progress / ArrivePortion).Clamp(0f, 1f);
		var remaining = 1f - arrival;
		var lift = remaining * remaining * ArriveHeight;
		var size = arrival;
		if (_isDeparting)
		{
			var departure = ((Time.Now - _departStartTime) / DepartSeconds).Clamp(0f, 1f);
			lift = departure * departure * DepartHeight;
			size = 1f - departure * departure;
		}

		var bob = System.MathF.Sin(Time.Now * BobSpeed) * BobHeight;
		var shipDiameter = _diameter * ShipToBeamDiameter;
		var fullScale = shipDiameter / ShipModelDiameter;
		_ship.LocalPosition = Vector3.Up * (_height + lift + bob);
		var targetVisibility = IsCoveringPlayer(shipRadius: shipDiameter * 0.5f) ? 0f : 1f;
		_visibility = _visibility.LerpTo(targetVisibility, Time.Delta * ClearViewSpeed);
		_ship.LocalRotation = Rotation.FromYaw(Time.Now * SpinDegreesPerSecond);
		_ship.LocalScale = fullScale * System.MathF.Max(0.01f, size * _visibility);
	}

	// The camera always centers the player, so a ship near the middle of the view is in front of them.
	private bool IsCoveringPlayer(float shipRadius)
	{
		var camera = Scene.Camera;
		if (!camera.IsValid())
		{
			return false;
		}

		var toShip = _ship.WorldPosition - camera.WorldPosition;
		var distance = System.MathF.Max(1f, toShip.Length);
		var angularRadius = System.MathF.Atan(shipRadius / distance).RadianToDegree();
		var viewAngle = Vector3.GetAngle(camera.WorldRotation.Forward, toShip);
		return viewAngle < angularRadius + PlayerClearance;
	}

	private ModelRenderer AddModel(string name, string modelPath)
	{
		var modelObject = new GameObject(
			parent: GameObject,
			enabled: true,
			name: name
		);
		modelObject.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		var renderer = modelObject.AddComponent<ModelRenderer>();
		renderer.Model = Model.Load(modelPath);
		return renderer;
	}
}

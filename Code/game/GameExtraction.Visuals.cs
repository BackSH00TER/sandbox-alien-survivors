using Sandbox;

public sealed partial class GameExtraction
{
	private GameObject _objectiveVisuals;
	private GameObject _helicopterVisual;
	private GameObject _rotorVisual;
	private GameObject _tailRotorVisual;
	private GameObject _boardingPerimeter;

	private void UpdateVisuals()
	{
		if (!ObjectivesPlaced)
		{
			return;
		}

		if (!_objectiveVisuals.IsValid())
		{
			CreateObjectiveVisuals();
		}

		var pickupVisible = ExtractionRules.PickupVisible(Phase, PickupCalledAt > 0f);
		_helicopterVisual.Enabled = pickupVisible;
		_boardingPerimeter.Enabled = pickupVisible && Phase != ExtractionPhase.Departed;
		if (!pickupVisible)
		{
			return;
		}

		_helicopterVisual.WorldPosition = TransportPosition;
		_rotorVisual.LocalRotation = Rotation.FromYaw(Time.Now * 1000f);
		var tailRotorAngles = new Angles(
			pitch: Time.Now * 1400f,
			yaw: 0f,
			roll: 0f
		);
		_tailRotorVisual.LocalRotation = Rotation.From(tailRotorAngles);
		if (Networking.IsHost)
		{
			EnsureDoorGuns();
		}
	}

	private void CreateObjectiveVisuals()
	{
		_objectiveVisuals = NewVisual(parent: GameObject, name: "Extraction objective visuals");
		var relay = NewVisual(parent: _objectiveVisuals, name: "Rescue radio relay");
		relay.WorldPosition = RelayPosition;
		AddVisualPart(
			parent: relay,
			name: "Radio",
			position: Vector3.Up * 28f,
			size: new Vector3(
				x: 44f,
				y: 36f,
				z: 56f
			),
			color: new Color(
				r: 0.22f,
				g: 0.28f,
				b: 0.23f
			)
		);
		AddVisualPart(
			parent: relay,
			name: "Radio console",
			position: new Vector3(
				x: 23f,
				y: 0f,
				z: 32f
			),
			size: new Vector3(
				x: 3f,
				y: 26f,
				z: 24f
			),
			color: new Color(
				r: 0.05f,
				g: 0.08f,
				b: 0.1f
			)
		);
		AddVisualPart(
			parent: relay,
			name: "Signal display",
			position: new Vector3(
				x: 25f,
				y: 0f,
				z: 36f
			),
			size: new Vector3(
				x: 2f,
				y: 18f,
				z: 9f
			),
			color: new Color(
				r: 0.4f,
				g: 0.85f,
				b: 0.55f
			)
		);
		AddVisualPart(
			parent: relay,
			name: "Antenna",
			position: Vector3.Up * 100f,
			size: new Vector3(
				x: 5f,
				y: 5f,
				z: 100f
			),
			color: Color.White
		);
		foreach (var height in new[] { 80f, 105f, 130f })
		{
			AddVisualPart(
				parent: relay,
				name: "Antenna crossbar",
				position: Vector3.Up * height,
				size: new Vector3(
					x: 6f,
					y: 65f,
					z: 4f
				),
				color: new Color(
					r: 0.55f,
					g: 0.6f,
					b: 0.58f
				)
			);
		}

		var zone = NewVisual(parent: _objectiveVisuals, name: "Pickup boarding perimeter");
		_boardingPerimeter = zone;
		zone.Enabled = false;
		zone.WorldPosition = LandingPosition;
		for (var i = 0; i < 32; i++)
		{
			var angle = i * 360f / 32f;
			var position = Rotation.FromYaw(angle).Forward * BoardingRadius + Vector3.Up * 3f;
			var part = AddVisualPart(
				parent: zone,
				name: "Boarding boundary",
				position: position,
				size: new Vector3(
					x: 8f,
					y: 28f,
					z: 4f
				),
				color: Color.Cyan
			);
			part.LocalRotation = Rotation.FromYaw(angle);
		}

		_helicopterVisual = NewVisual(parent: _objectiveVisuals, name: "Rescue helicopter");
		_helicopterVisual.WorldPosition = LandingPosition;
		var hull = new Color(
			r: 0.18f,
			g: 0.3f,
			b: 0.25f
		);
		AddVisualPart(
			parent: _helicopterVisual,
			name: "Cabin",
			position: Vector3.Up * 90f,
			size: new Vector3(
				x: 230f,
				y: 120f,
				z: 100f
			),
			color: hull,
			rounded: true
		);
		AddVisualPart(
			parent: _helicopterVisual,
			name: "Cockpit",
			position: Vector3.Forward * 100f + Vector3.Up * 95f,
			size: new Vector3(
				x: 100f,
				y: 100f,
				z: 70f
			),
			color: new Color(
				r: 0.08f,
				g: 0.16f,
				b: 0.22f
			),
			rounded: true
		);
		AddVisualPart(
			parent: _helicopterVisual,
			name: "Tail",
			position: Vector3.Backward * 190f + Vector3.Up * 100f,
			size: new Vector3(
				x: 200f,
				y: 26f,
				z: 30f
			),
			color: hull,
			rounded: true
		);
		AddVisualPart(
			parent: _helicopterVisual,
			name: "Boarding ramp",
			position: Vector3.Left * 88f + Vector3.Up * 8f,
			size: new Vector3(
				x: 110f,
				y: 80f,
				z: 8f
			),
			color: Color.White
		);
		foreach (var side in new[] { -1f, 1f })
		{
			AddVisualPart(
				parent: _helicopterVisual,
				name: "Open cabin door",
				position: new Vector3(
					x: -10f,
					y: side * 59f,
					z: 87f
				),
				size: new Vector3(
					x: 65f,
					y: 4f,
					z: 64f
				),
				color: new Color(
					r: 0.035f,
					g: 0.045f,
					b: 0.04f
				)
			);
			AddVisualPart(
				parent: _helicopterVisual,
				name: "Door frame",
				position: new Vector3(
					x: 26f,
					y: side * 63f,
					z: 90f
				),
				size: new Vector3(
					x: 5f,
					y: 7f,
					z: 68f
				),
				color: new Color(
					r: 0.6f,
					g: 0.65f,
					b: 0.6f
				)
			);
			AddVisualPart(
				parent: _helicopterVisual,
				name: "Door gun mount",
				position: new Vector3(
					x: -35f,
					y: side * 72f,
					z: 80f
				),
				size: new Vector3(
					x: 12f,
					y: 40f,
					z: 12f
				),
				color: new Color(
					r: 0.2f,
					g: 0.2f,
					b: 0.2f
				)
			);
			AddVisualPart(
				parent: _helicopterVisual,
				name: "Landing skid",
				position: Vector3.Left * (side * 60f) + Vector3.Up * 24f,
				size: new Vector3(
					x: 220f,
					y: 8f,
					z: 8f
				),
				color: hull
			);
		}

		AddVisualPart(
			parent: _helicopterVisual,
			name: "Tail fin",
			position: new Vector3(
				x: -280f,
				y: 0f,
				z: 130f
			),
			size: new Vector3(
				x: 48f,
				y: 10f,
				z: 80f
			),
			color: hull
		);
		AddVisualPart(
			parent: _helicopterVisual,
			name: "Tail stabilizer",
			position: new Vector3(
				x: -250f,
				y: 0f,
				z: 100f
			),
			size: new Vector3(
				x: 30f,
				y: 110f,
				z: 7f
			),
			color: hull
		);
		_tailRotorVisual = NewVisual(parent: _helicopterVisual, name: "Tail rotor");
		_tailRotorVisual.LocalPosition = new Vector3(
			x: -280f,
			y: 14f,
			z: 145f
		);
		AddVisualPart(
			parent: _tailRotorVisual,
			name: "Tail rotor blade",
			position: Vector3.Zero,
			size: new Vector3(
				x: 6f,
				y: 6f,
				z: 75f
			),
			color: Color.Black
		);

		_rotorVisual = NewVisual(parent: _helicopterVisual, name: "Main rotor");
		_rotorVisual.LocalPosition = Vector3.Up * 150f;
		foreach (var angle in new[] { 0f, 90f })
		{
			var blade = AddVisualPart(
				parent: _rotorVisual,
				name: "Rotor blade",
				position: Vector3.Zero,
				size: new Vector3(
					x: 390f,
					y: 12f,
					z: 4f
				),
				color: hull
			);
			blade.LocalRotation = Rotation.FromYaw(angle);
		}
	}

	private void EnsureDoorGuns()
	{
		foreach (var side in new[] { -1f, 1f })
		{
			if (Scene.GetAllComponents<GameExtractionDoorGun>().Any(gun => gun.Extraction == this && gun.Side == side))
			{
				continue;
			}

			GameExtractionDoorGun.Spawn(extraction: this, side: side);
		}
	}

	private static GameObject NewVisual(GameObject parent, string name)
	{
		var visual = new GameObject(
			parent: parent,
			enabled: true,
			name: name
		);
		visual.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		return visual;
	}

	private static GameObject AddVisualPart(
		GameObject parent,
		string name,
		Vector3 position,
		Vector3 size,
		Color color,
		bool rounded = false
	)
	{
		var part = NewVisual(parent: parent, name: name);
		part.LocalPosition = position;
		var renderer = part.AddComponent<ModelRenderer>();
		renderer.Model = Model.Load(rounded ? "models/dev/sphere.vmdl" : "models/dev/box.vmdl");
		renderer.Tint = color;
		var bounds = renderer.Model.Bounds.Size;
		part.LocalScale = new Vector3(
			x: size.x / bounds.x,
			y: size.y / bounds.y,
			z: size.z / bounds.z
		);
		return part;
	}

	protected override void OnDestroy()
	{
		if (_objectiveVisuals.IsValid())
		{
			_objectiveVisuals.Destroy();
		}
	}
}

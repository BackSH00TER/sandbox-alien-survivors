using Sandbox;

public sealed partial class GameExtraction
{
	private GameObject _objectiveVisuals;
	private GameObject _helicopterVisual;
	private GameObject _rotorVisual;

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

		var pickupVisible = Phase is ExtractionPhase.Inbound or ExtractionPhase.Boarding
			|| (Phase == ExtractionPhase.Departed && PickupCalledAt > 0f);
		_helicopterVisual.Enabled = pickupVisible;
		if (!pickupVisible)
		{
			return;
		}

		var height = Phase == ExtractionPhase.Inbound ? (SecondsRemaining / 6f).Clamp(0f, 1f) * 650f : 0f;
		if (Phase == ExtractionPhase.Departed && Manager.IsValid())
		{
			height = System.MathF.Max(0f, GetComponent<GameRoundState>().RoundClock.Relative - Manager.ElapsedSeconds) * 180f;
		}

		_helicopterVisual.WorldPosition = LandingPosition + Vector3.Up * height;
		_rotorVisual.LocalRotation = Rotation.FromYaw(Time.Now * 1000f);
	}

	private void CreateObjectiveVisuals()
	{
		_objectiveVisuals = NewVisual(parent: GameObject, name: "Extraction objective visuals");
		var relay = NewVisual(parent: _objectiveVisuals, name: "Rescue radio relay");
		relay.WorldPosition = RelayPosition;
		AddVisualPart(
			parent: relay,
			name: "Radio",
			position: Vector3.Up * 30f,
			size: new Vector3(
				x: 45f,
				y: 45f,
				z: 60f
			),
			color: Color.Cyan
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
		var zone = NewVisual(parent: _objectiveVisuals, name: "Pickup boarding perimeter");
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
			position: Vector3.Up * 95f,
			size: new Vector3(
				x: 180f,
				y: 95f,
				z: 75f
			),
			color: hull
		);
		AddVisualPart(
			parent: _helicopterVisual,
			name: "Cockpit",
			position: Vector3.Forward * 100f + Vector3.Up * 95f,
			size: new Vector3(
				x: 35f,
				y: 80f,
				z: 55f
			),
			color: Color.Cyan
		);
		AddVisualPart(
			parent: _helicopterVisual,
			name: "Tail",
			position: Vector3.Backward * 165f + Vector3.Up * 100f,
			size: new Vector3(
				x: 165f,
				y: 20f,
				z: 20f
			),
			color: hull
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
		Color color
	)
	{
		var part = NewVisual(parent: parent, name: name);
		part.LocalPosition = position;
		var renderer = part.AddComponent<ModelRenderer>();
		renderer.Model = Model.Load("models/dev/box.vmdl");
		renderer.Tint = color;
		part.LocalScale = size / renderer.Model.Bounds.Size.x;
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

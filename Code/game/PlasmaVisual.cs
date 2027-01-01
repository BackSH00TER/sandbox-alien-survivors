using Sandbox;

/// <summary>Local unlit energy bolts, orbiting charge sparks and a host-broadcast inward rupture.</summary>
public sealed class PlasmaVisual : Component
{
	private enum VisualKind
	{
		Bolt,
		Charges,
		Rupture
	}

	private const float RuptureLifetime = 0.5f;
	private const int RingSegments = 24;
	private VisualKind _kind;
	private GameEnemy _enemy;
	private float _startedAt;
	private readonly List<LineRenderer> _lines = new();

	public static void AttachCharges(GameEnemy enemy)
	{
		var visual = Create(parent: enemy.GameObject, kind: VisualKind.Charges);
		visual._enemy = enemy;
	}

	private void BuildChargeLines()
	{
		for (int index = 0; index < PlasmaInstability.ChargesToRupture; index++)
		{
			var haloColor = new Color(
				r: 0.65f,
				g: 0.2f,
				b: 1f
			);
			AddLine(
				points: 3,
				width: 8f,
				color: haloColor
			);
			AddLine(
				points: 3,
				width: 2f,
				color: Color.White
			);
		}
	}

	public static void AttachBolt(GameObject parent)
	{
		var visual = Create(parent: parent, kind: VisualKind.Bolt);
		var haloColor = new Color(
			r: 0.65f,
			g: 0.2f,
			b: 1f
		);
		var trailColor = new Color(
			r: 0.45f,
			g: 0.1f,
			b: 1f,
			a: 0.6f
		);
		visual.AddLine(
			points: 3,
			width: 10f,
			color: haloColor
		);
		visual.AddLine(
			points: 3,
			width: 3f,
			color: Color.White
		);
		visual.AddLine(
			points: 3,
			width: 3f,
			color: trailColor
		);
	}

	public static void SpawnRupture(Scene scene, Vector3 position)
	{
		var root = scene.CreateObject();
		root.Name = "Plasma Rupture";
		root.WorldPosition = position;
		root.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		var visual = root.AddComponent<PlasmaVisual>();
		visual._kind = VisualKind.Rupture;
		visual._startedAt = Time.Now;
		var ringColor = new Color(
			r: 0.65f,
			g: 0.2f,
			b: 1f
		);
		visual.AddLine(
			points: RingSegments + 1,
			width: 5f,
			color: ringColor
		);
		for (int index = 0; index < 3; index++)
		{
			visual.AddLine(
				points: 3,
				width: 4f,
				color: Color.White
			);
		}
	}

	private static PlasmaVisual Create(GameObject parent, VisualKind kind)
	{
		var root = new GameObject(
			parent,
			true,
			$"Plasma {kind}"
		);
		root.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		var visual = root.AddComponent<PlasmaVisual>();
		visual._kind = kind;
		return visual;
	}

	private void AddLine(
		int points,
		float width,
		Color color
	)
	{
		var lineObject = new GameObject(
			GameObject,
			true,
			"Energy"
		);
		lineObject.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		var line = lineObject.AddComponent<LineRenderer>();
		line.UseVectorPoints = true;
		line.VectorPoints = new List<Vector3>();
		for (int index = 0; index < points; index++)
		{
			line.VectorPoints.Add(WorldPosition);
		}

		line.Face = SceneLineObject.FaceMode.Cylinder;
		line.CylinderSegments = 6;
		line.Opaque = false;
		line.Additive = true;
		line.CastShadows = false;
		line.Lighting = false;
		line.Width = width;
		line.Color = color;
		_lines.Add(line);
	}

	protected override void OnUpdate()
	{
		switch (_kind)
		{
			case VisualKind.Bolt:
				UpdateBolt();
				break;
			case VisualKind.Charges:
				UpdateCharges();
				break;
			case VisualKind.Rupture:
				UpdateRupture();
				break;
		}
	}

	private void UpdateBolt()
	{
		var forward = WorldRotation.Forward;
		var pulse = 1f + System.MathF.Sin(Time.Now * 35f) * 0.15f;
		for (int index = 0; index < 2; index++)
		{
			_lines[index].VectorPoints[0] = WorldPosition - forward * 5f;
			_lines[index].VectorPoints[1] = WorldPosition;
			_lines[index].VectorPoints[2] = WorldPosition + forward * 5f;
			_lines[index].Width = (index == 0 ? 10f : 3f) * pulse;
		}

		_lines[2].VectorPoints[0] = WorldPosition - forward * 28f;
		_lines[2].VectorPoints[1] = WorldPosition - forward * 12f;
		_lines[2].VectorPoints[2] = WorldPosition;
	}

	private void UpdateCharges()
	{
		var count = _enemy.IsValid() && _enemy.Active && _enemy.Health > 0f ? _enemy.PlasmaCharges : 0;
		if (_lines.Count == 0)
		{
			if (count == 0)
			{
				return;
			}

			BuildChargeLines();
		}

		var center = WorldPosition + Vector3.Up * 44f;
		for (int index = 0; index < PlasmaInstability.ChargesToRupture; index++)
		{
			var visible = index < count;
			var halo = _lines[index * 2];
			var core = _lines[index * 2 + 1];
			halo.Enabled = visible;
			core.Enabled = visible;
			if (!visible)
			{
				continue;
			}

			var angle = Time.Now * 160f + index * 120f;
			var orbit = Rotation.FromYaw(angle).Forward;
			var tangent = Rotation.FromYaw(angle + 90f).Forward;
			var position = center + orbit * 25f + Vector3.Up * System.MathF.Sin(angle.DegreeToRadian()) * 8f;
			UpdateSpark(
				line: halo,
				position: position,
				tangent: tangent
			);
			UpdateSpark(
				line: core,
				position: position,
				tangent: tangent
			);

			halo.Width = 7f + System.MathF.Sin(Time.Now * 12f + index) * 2f;
		}
	}

	private static void UpdateSpark(
		LineRenderer line,
		Vector3 position,
		Vector3 tangent
	)
	{
		line.VectorPoints[0] = position - tangent * 4f;
		line.VectorPoints[1] = position;
		line.VectorPoints[2] = position + tangent * 4f;
	}

	private void UpdateRupture()
	{
		var elapsed = Time.Now - _startedAt;
		if (elapsed >= RuptureLifetime)
		{
			GameObject.Destroy();
			return;
		}

		var collapsing = elapsed < 0.22f;
		var radius = collapsing ? 34f * (1f - elapsed / 0.22f) : 5f;
		var fade = collapsing ? 1f : (RuptureLifetime - elapsed) / (RuptureLifetime - 0.22f);
		var ring = _lines[0];
		ring.Color = new Color(
			r: 0.65f,
			g: 0.2f,
			b: 1f,
			a: fade
		);
		for (int index = 0; index <= RingSegments; index++)
		{
			var direction = Rotation.FromYaw(index * 360f / RingSegments).Forward;
			ring.VectorPoints[index] = WorldPosition + direction * radius;
		}

		for (int index = 1; index < _lines.Count; index++)
		{
			var direction = index == 3 ? Vector3.Up : Rotation.FromYaw(index * 90f).Forward;
			var length = collapsing ? radius * 0.3f : 24f * fade;
			var line = _lines[index];
			line.VectorPoints[0] = WorldPosition - direction * length;
			line.VectorPoints[1] = WorldPosition;
			line.VectorPoints[2] = WorldPosition + direction * length;
			line.Color = Color.White.WithAlpha(fade);
			line.Width = collapsing ? 2f : 8f * fade;
		}
	}
}

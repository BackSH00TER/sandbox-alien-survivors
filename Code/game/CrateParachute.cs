using Sandbox;

/// <summary>Local, non-colliding canopy and suspension lines; the crate keeps its authored model.</summary>
internal static class CrateParachute
{
	public static GameObject Create(GameObject parent)
	{
		var canopy = new GameObject(
			parent: parent,
			enabled: true,
			name: "Crate Parachute"
		);
		canopy.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		var creamVertices = new VertexBuffer();
		var greenVertices = new VertexBuffer();
		creamVertices.Init(useIndexBuffer: true);
		greenVertices.Init(useIndexBuffer: true);
		for (var segment = 0; segment < 16; segment++)
		{
			var angle = segment * System.MathF.Tau / 16f;
			var nextAngle = (segment + 1) * System.MathF.Tau / 16f;
			var edge = new Vector3(
				x: System.MathF.Cos(angle) * 38f,
				y: System.MathF.Sin(angle) * 38f,
				z: 68f
			);
			var nextEdge = new Vector3(
				x: System.MathF.Cos(nextAngle) * 38f,
				y: System.MathF.Sin(nextAngle) * 38f,
				z: 68f
			);
			var peak = Vector3.Up * 88f;
			var vertices = segment % 4 < 2 ? creamVertices : greenVertices;
			var normal = Vector3.Cross(edge - peak, nextEdge - peak).Normal;
			var top = new Vertex { Position = peak, Normal = normal, Color = Color.White };
			var first = new Vertex { Position = edge, Normal = normal, Color = Color.White };
			var second = new Vertex { Position = nextEdge, Normal = normal, Color = Color.White };
			vertices.AddTriangle(
				a: top,
				b: first,
				c: second
			);
			vertices.AddTriangle(
				a: second,
				b: first,
				c: top
			);

			if (segment % 2 != 0)
			{
				continue;
			}

			var lineObject = new GameObject(
				parent: canopy,
				enabled: true,
				name: "Parachute Cord"
			);
			lineObject.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
			lineObject.LocalPosition = edge;
			var line = lineObject.AddComponent<LineRenderer>();
			line.UseVectorPoints = true;
			line.VectorPoints = new List<Vector3> { Vector3.Zero, Vector3.Zero };
			line.Width = 0.7f;
			line.Color = Color.White;
			line.Lighting = false;
		}

		var creamMaterial = Material.Load("materials/mat_flat_cream.vmat");
		var greenMaterial = Material.Load("materials/mat_flat_army_green.vmat");
		var creamMesh = new Mesh(creamMaterial);
		var greenMesh = new Mesh(greenMaterial);
		creamMesh.CreateBuffers(creamVertices);
		greenMesh.CreateBuffers(greenVertices);
		var builder = Model.Builder;
		builder.AddMesh(creamMesh);
		builder.AddMesh(greenMesh);
		var renderer = canopy.AddComponent<ModelRenderer>();
		renderer.Model = builder.Create();
		Update(canopy);
		return canopy;
	}

	public static void Update(GameObject canopy)
	{
		foreach (var line in canopy.GetComponentsInChildren<LineRenderer>())
		{
			var edge = line.GameObject.LocalPosition;
			var anchor = new Vector3(
				x: edge.x * 0.45f,
				y: edge.y * 0.45f,
				z: 20f
			);
			line.VectorPoints[0] = canopy.WorldPosition + edge;
			line.VectorPoints[1] = canopy.WorldPosition + anchor;
		}
	}
}

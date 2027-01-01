using Sandbox;

/// <summary>Local geometry follows host-replicated charges, including late joins.</summary>
public sealed class GameForceFieldVisual : Component
{
	private GamePlayer _player;
	private GameObject _root;
	private readonly List<LineRenderer> _rings = new();
	private int _previousHits;
	private float _flashUntil;

	protected override void OnStart()
	{
		_player = GetComponent<GamePlayer>();
	}

	protected override void OnUpdate()
	{
		var visible = _player.IsValid() && _player.ForceFieldVisible;
		if (visible && !_root.IsValid())
		{
			BuildField();
		}

		if (_root.IsValid())
		{
			_root.Enabled = visible;
		}

		if (!visible)
		{
			_previousHits = 0;
			return;
		}

		if (_previousHits > _player.ForceFieldHits)
		{
			_flashUntil = Time.Now + 0.2f;
		}
		_previousHits = _player.ForceFieldHits;
		var flash = Time.Now < _flashUntil;
		var fraction = _player.ForceFieldHits / (float)_player.ForceFieldCapacity;
		var color = flash ? Color.White : new Color(
			r: 0.15f,
			g: 0.7f + fraction * 0.3f,
			b: 1f,
			a: 0.45f + fraction * 0.4f
		);
		var center = WorldPosition + Vector3.Up * 38f;
		for (int ringIndex = 0; ringIndex < _rings.Count; ringIndex++)
		{
			var ring = _rings[ringIndex];
			ring.Color = color;
			for (int point = 0; point <= 48; point++)
			{
				var angle = point * (2f * System.MathF.PI / 48);
				var x = System.MathF.Cos(angle) * 42f;
				var y = System.MathF.Sin(angle) * 42f;
				var offset = ringIndex switch
				{
					0 => new Vector3(
						x: x,
						y: y,
						z: 0f
					),
					1 => new Vector3(
						x: x,
						y: 0f,
						z: y
					),
					_ => new Vector3(
						x: 0f,
						y: x,
						z: y
					)
				};
				ring.VectorPoints[point] = center + offset;
			}
		}
	}

	private void BuildField()
	{
		_root = new GameObject(
			parent: GameObject,
			enabled: true,
			name: "Alien Force Field"
		);
		_root.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		for (int index = 0; index < 3; index++)
		{
			var ringObject = new GameObject(
				parent: _root,
				enabled: true,
				name: $"Field ring {index}"
			);
			ringObject.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
			var ring = ringObject.AddComponent<LineRenderer>();
			ring.UseVectorPoints = true;
			ring.VectorPoints = Enumerable.Repeat(Vector3.Zero, 49).ToList();
			ring.Width = 1.8f;
			ring.Opaque = false;
			ring.Additive = true;
			ring.CastShadows = false;
			ring.Lighting = false;
			_rings.Add(ring);
		}
	}

	protected override void OnDisabled()
	{
		if (_root.IsValid())
		{
			_root.Destroy();
		}
		_rings.Clear();
		_previousHits = 0;
		_flashUntil = 0f;
	}
}

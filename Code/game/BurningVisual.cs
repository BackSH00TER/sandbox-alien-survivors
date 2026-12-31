using Sandbox;

/// <summary>Local-only placeholder flames, shown from the enemy's synchronized fire stack count.</summary>
public sealed class BurningVisual : Component
{
	private const int OuterFlameCount = 7;
	private const int CoreFlameCount = 3;
	private const float OuterFlameRadius = 17f;
	private const float CoreFlameRadius = 6f;
	private const float SizePerExtraStack = 0.15f;
	private const float MaximumSize = 1.5f;
	private GameEnemy _enemy;
	private GameObject _visualRoot;
	private readonly List<LineRenderer> _flames = new();

	protected override void OnStart()
	{
		_enemy = GetComponent<GameEnemy>();
		if (!_enemy.IsValid())
		{
			Log.Error("BurningVisual requires an GameEnemy component.");
			Enabled = false;
		}
	}

	protected override void OnUpdate()
	{
		var isBurning = _enemy.IsValid() && _enemy.Active && _enemy.Health > 0f
			&& _enemy.EffectStackCount(GameDamageType.Fire) > 0;
		if (isBurning && !_visualRoot.IsValid())
		{
			BuildFlames();
		}

		if (_visualRoot.IsValid() && _visualRoot.Enabled != isBurning)
		{
			_visualRoot.Enabled = isBurning;
		}

		if (!isBurning)
		{
			return;
		}

		UpdateFlames();
	}

	private void BuildFlames()
	{
		_flames.Clear();
		_visualRoot = new GameObject(GameObject, true, "Burning Visual");
		_visualRoot.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;

		// Line renderers stay separate from the model's blood and hit-flash material passes.
		for (int flameIndex = 0; flameIndex < OuterFlameCount + CoreFlameCount; flameIndex++)
		{
			var flameObject = new GameObject(_visualRoot, true, $"Flame {flameIndex + 1}");
			flameObject.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
			var flame = flameObject.AddComponent<LineRenderer>();
			flame.UseVectorPoints = true;
			flame.VectorPoints = new List<Vector3> { Vector3.Zero, Vector3.Zero, Vector3.Zero };
			flame.Face = SceneLineObject.FaceMode.Cylinder;
			flame.CylinderSegments = 6;
			flame.Opaque = false;
			flame.Additive = true;
			flame.CastShadows = false;
			flame.Lighting = false;
			_flames.Add(flame);
		}
	}

	private void UpdateFlames()
	{
		var extraStacks = _enemy.EffectStackCount(GameDamageType.Fire) - 1;
		var size = System.MathF.Min(MaximumSize, 1f + extraStacks * SizePerExtraStack);
		for (int flameIndex = 0; flameIndex < _flames.Count; flameIndex++)
		{
			UpdateFlame(flameIndex: flameIndex, size: size);
		}
	}

	private void UpdateFlame(int flameIndex, float size)
	{
		var isCore = flameIndex >= OuterFlameCount;
		var ringIndex = isCore ? flameIndex - OuterFlameCount : flameIndex;
		var ringCount = isCore ? CoreFlameCount : OuterFlameCount;
		var ringRadius = isCore ? CoreFlameRadius : OuterFlameRadius;
		var angle = ringIndex * (2f * System.MathF.PI / ringCount);
		var outward = Rotation.FromYaw(angle.RadianToDegree()).Forward;

		// Neighboring flames start at different heights, so the whole body stays covered while each one rises.
		var rise = (Time.Now * 1.3f + ringIndex * 0.38f) % 1f;
		var flicker = System.MathF.Sin(Time.Now * 13f + flameIndex * 2.7f);
		var basePosition = WorldPosition + outward * ringRadius + Vector3.Up * (2f + rise * 44f);
		var height = (34f + flicker * 8f) * size;

		var flame = _flames[flameIndex];
		flame.VectorPoints[0] = basePosition;
		flame.VectorPoints[1] = basePosition + Vector3.Up * height * 0.45f + outward * (3f + flicker * 4f);
		flame.VectorPoints[2] = basePosition + Vector3.Up * height - outward * 4f;

		var width = isCore ? 9f : 13f;
		var fade = 0.75f * (1f - rise * rise);
		var baseWidth = (width + flicker * 2f) * (1f - rise * 0.5f) * size;
		flame.Width = new Curve(
			new Curve.Frame(0f, baseWidth * 0.6f),
			new Curve.Frame(0.35f, baseWidth),
			new Curve.Frame(1f, 0f)
		);
		flame.Color = isCore
			? new Color(
				r: 1f,
				g: 0.65f,
				b: 0.12f,
				a: fade
			)
			: new Color(
				r: 1f,
				g: 0.22f + rise * 0.2f,
				b: 0.02f,
				a: fade
			);
	}

	protected override void OnDisabled()
	{
		if (_visualRoot.IsValid())
		{
			_visualRoot.Destroy();
		}

		_flames.Clear();
	}
}

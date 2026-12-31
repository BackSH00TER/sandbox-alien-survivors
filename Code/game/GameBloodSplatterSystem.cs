using Sandbox;

/// <summary>Spawns local-only blood sprays and ground splats on each peer, within scene-wide limits.</summary>
public sealed class GameBloodSplatterSystem : GameObjectSystem<GameBloodSplatterSystem>
{
	// Matches the alien blood that enemy_blood.shader draws on wounded models.
	private static readonly Color BloodColor = new(
		r: 0.03f,
		g: 0.3f,
		b: 0.18f
	);
	private const int DecalVariants = 4;

	private readonly List<GameObject> _decals = new();
	private readonly List<GameObject> _bursts = new();
	private Sprite _dropSprite;
	private DecalDefinition[] _decalDefinitions;

	public GameBloodSplatterSystem(Scene scene) : base(scene)
	{
	}

	public int ActiveDecals => _decals.Count;
	public int ActiveBursts => _bursts.Count;

	/// <param name="position">Wound position in world space.</param>
	/// <param name="direction">Direction the blood travels. Zero sprays evenly.</param>
	/// <param name="scale">Size relative to a regular enemy.</param>
	/// <param name="isKill">Deaths spray more and always leave ground splats.</param>
	public void Splatter(
		Vector3 position,
		Vector3 direction,
		float scale,
		bool isKill
	)
	{
		_decals.RemoveAll(decal => !decal.IsValid());
		_bursts.RemoveAll(burst => !burst.IsValid());
		var flatDirection = direction.WithZ(0f).Normal;
		SpawnBurst(
			position: position,
			direction: flatDirection,
			scale: scale,
			isKill: isKill
		);

		var decalCount = 0;
		if (isKill)
		{
			decalCount = Game.Random.Int(2, 3);
		}
		else if (Game.Random.Float() < BloodSplatterRules.HitDecalChance(_decals.Count))
		{
			decalCount = 1;
		}

		for (var index = 0; index < decalCount; index++)
		{
			SpawnDecal(
				position: position,
				direction: flatDirection,
				scale: scale,
				isKill: isKill
			);
		}
	}

	private void SpawnBurst(
		Vector3 position,
		Vector3 direction,
		float scale,
		bool isKill
	)
	{
		var count = BloodSplatterRules.ParticleCount(isKill: isKill, activeBursts: _bursts.Count);
		if (count <= 0)
		{
			return;
		}

		var burst = CreateObject("Blood Burst");
		burst.WorldPosition = position;
		burst.WorldRotation = Rotation.LookAt(direction + Vector3.Up * 0.6f);

		var effect = burst.AddComponent<ParticleEffect>();
		effect.MaxParticles = count;
		effect.Lifetime = new ParticleFloat(0.35f, 0.75f);
		effect.StartVelocity = new ParticleFloat(90f * scale, 260f * scale);
		effect.Force = true;
		effect.ForceDirection = Vector3.Down * 800f;
		effect.ForceScale = 1f;
		effect.ApplyShape = true;
		effect.Scale = new ParticleFloat(1.5f * scale, 5f * scale);
		effect.ApplyColor = true;
		effect.Tint = BloodColor;

		var emitter = burst.AddComponent<ParticleConeEmitter>();
		emitter.Loop = false;
		emitter.DestroyOnEnd = true;
		emitter.Duration = 0.05f;
		emitter.Rate = 0f;
		emitter.Burst = count;
		emitter.ConeAngle = isKill || direction.IsNearZeroLength ? 70f : 30f;

		var renderer = burst.AddComponent<ParticleSpriteRenderer>();
		renderer.Sprite = _dropSprite ??= CreateDropSprite();
		renderer.Lighting = true;
		renderer.FaceVelocity = true;
		burst.Enabled = true;
		_bursts.Add(burst);
	}

	private void SpawnDecal(
		Vector3 position,
		Vector3 direction,
		float scale,
		bool isKill
	)
	{
		var spread = Vector3.Random.WithZ(0f) * (isKill ? 40f : 16f) * scale;
		var carry = direction * Game.Random.Float(10f, 60f) * scale;
		var above = position + spread + carry;
		var ground = Scene.Trace.FromTo(above, above + Vector3.Down * 300f).IgnoreDynamic().Run();
		if (!ground.Hit || ground.StartedSolid)
		{
			return;
		}

		while (_decals.Count >= BloodSplatterRules.MaxDecals)
		{
			_decals[0].Destroy();
			_decals.RemoveAt(0);
		}

		var decalObject = CreateObject("Blood Decal");
		decalObject.WorldPosition = ground.EndPosition + ground.Normal * 2f;
		var facing = Rotation.LookAt(-ground.Normal);
		var spin = Rotation.FromAxis(ground.Normal, Game.Random.Float(0f, 360f));
		decalObject.WorldRotation = spin * facing;

		_decalDefinitions ??= Enumerable.Range(1, DecalVariants).Select(CreateDecalDefinition).ToArray();
		var definition = Game.Random.FromArray(_decalDefinitions);
		var decal = decalObject.AddComponent<Decal>();
		decal.Decals = new List<DecalDefinition> { definition };
		decal.Depth = 12f;
		// Lets the engine drop splats before gameplay decals when its own budget runs out.
		decal.Transient = true;

		var splat = decalObject.AddComponent<GameBloodDecal>();
		splat.Decal = decal;
		splat.Color = BloodColor;
		splat.Size = (isKill ? Game.Random.Float(1.8f, 3f) : Game.Random.Float(0.7f, 1.2f)) * scale;
		splat.Lifetime = isKill ? BloodSplatterRules.KillDecalLifetime : BloodSplatterRules.HitDecalLifetime;
		decalObject.Enabled = true;
		_decals.Add(decalObject);
	}

	private static Sprite CreateDropSprite()
	{
		const int size = 32;
		var pixels = BloodSplatShape.Drop(size);
		var texture = CreateTexture(size: size, pixels: pixels);
		return Sprite.FromTexture(texture);
	}

	private static DecalDefinition CreateDecalDefinition(int seed)
	{
		const int size = 256;
		var pixels = BloodSplatShape.Splat(size: size, seed: seed);
		return new DecalDefinition
		{
			ColorTexture = CreateTexture(size: size, pixels: pixels),
			ColorMix = 1f,
			Width = 32f,
			Height = 32f
		};
	}

	private static Texture CreateTexture(int size, byte[] pixels)
	{
		return Texture.Create(size, size).WithData(pixels).WithMips().Finish();
	}

	private GameObject CreateObject(string name)
	{
		// Particle emitters read their settings when enabled, so callers enable the object once it is configured.
		var created = Scene.CreateObject(false);
		created.Name = name;
		created.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		return created;
	}
}

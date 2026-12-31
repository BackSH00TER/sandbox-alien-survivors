using Sandbox;

/// <summary>A local-only ground splat that spreads, fades and removes itself.</summary>
public sealed class GameBloodDecal : Component
{
	public Decal Decal { get; set; }
	public Color Color { get; set; }
	public float Size { get; set; }
	public float Lifetime { get; set; }

	private TimeSince _age;

	protected override void OnStart()
	{
		_age = 0f;
		UpdateDecal();
	}

	protected override void OnUpdate()
	{
		if (_age >= Lifetime)
		{
			GameObject.Destroy();
			return;
		}

		UpdateDecal();
	}

	private void UpdateDecal()
	{
		var alpha = BloodSplatterRules.DecalAlpha(age: _age, lifetime: Lifetime);
		Decal.Size = Vector2.One * Size * BloodSplatterRules.DecalScale(_age);
		Decal.ColorTint = Color.WithAlpha(alpha);
	}
}

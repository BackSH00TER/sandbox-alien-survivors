using Sandbox;

/// <summary>Short-lived local streak along the edge of a melee swing, showing its true reach and angle.</summary>
public sealed class MeleeSwingVisual : Component
{
	private const int SegmentCount = 20;
	private const float StreakWidth = 14f;
	private GamePlayer _player;
	private Vector3 _forward;
	private float _range;
	private float _swingDegrees;
	private float _startTime;
	private float _duration;
	private LineRenderer _streak;

	public static void Spawn(
		GamePlayer player,
		Vector3 forward,
		float range,
		float swingDegrees,
		float duration
	)
	{
		var visualObject = player.Scene.CreateObject();
		visualObject.Name = "Melee Swing";
		visualObject.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		var visual = visualObject.AddComponent<MeleeSwingVisual>();
		visual._player = player;
		visual._forward = forward;
		visual._range = range;
		visual._swingDegrees = swingDegrees;
		visual._startTime = Time.Now;
		visual._duration = duration;
		visual._streak = visualObject.AddComponent<LineRenderer>();
		visual._streak.UseVectorPoints = true;
		visual._streak.VectorPoints = new List<Vector3>();
		for (var index = 0; index <= SegmentCount; index++)
		{
			visual._streak.VectorPoints.Add(player.WorldPosition);
		}

		visual._streak.Opaque = false;
		visual._streak.Additive = true;
		visual._streak.CastShadows = false;
		visual._streak.Lighting = false;
		visual.UpdateStreak(progress: 0f);
	}

	protected override void OnUpdate()
	{
		var progress = (Time.Now - _startTime) / _duration;
		if (progress >= 1f || !_player.IsValid())
		{
			GameObject.Destroy();
			return;
		}

		UpdateStreak(progress);
	}

	private void UpdateStreak(float progress)
	{
		// Reveal the arc as the weapon crosses it, then fade during the return.
		var pose = WeaponSwing.Evaluate(progress: progress, startPose: WeaponSwing.Stance);
		var sweep = progress >= WeaponSwing.FollowThroughTime ? 1f : (pose.WeaponYaw / _swingDegrees + 0.5f).Clamp(0f, 1f);
		var fadeLength = 1f - WeaponSwing.ContactTime;
		var fade = ((1f - progress) / fadeLength * 1.6f - 0.6f).Clamp(0f, 1f);
		var center = _player.WorldPosition + Vector3.Up * GameWeaponProjectile.CollisionHeight;
		var radius = System.MathF.Max(1f, _range - StreakWidth * 0.5f);
		for (var index = 0; index <= SegmentCount; index++)
		{
			var fraction = index / (float)SegmentCount * sweep;
			var direction = Rotation.FromYaw(_swingDegrees * (fraction - 0.5f)) * _forward;
			_streak.VectorPoints[index] = center + direction * radius;
		}

		// Taper the tail so the streak reads as motion.
		var tail = new Curve.Frame(0f, 0f);
		var head = new Curve.Frame(1f, StreakWidth * fade);
		_streak.Width = new Curve(tail, head);
		_streak.Color = new Color(
			r: 1f,
			g: 0.9f,
			b: 0.7f,
			a: 0.5f * fade
		);
	}
}

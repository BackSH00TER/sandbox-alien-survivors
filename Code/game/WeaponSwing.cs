using System;

/// <summary>
/// Upper body pose while holding a melee weapon, relative to the aim: +X forward, +Y left, +Z up.
/// Angles are in degrees, and positive yaw is to the player's left.
/// </summary>
internal readonly struct MeleePose
{
	/// <summary>Where the hands hold the weapon, measured from the base of the spine.</summary>
	public Vector3 Grip { get; init; }
	public float TorsoYaw { get; init; }
	public float WeaponYaw { get; init; }
	/// <summary>Positive raises the tip of the weapon.</summary>
	public float WeaponPitch { get; init; }
}

/// <summary>
/// Visual swing of a melee weapon, from a batting stance: the torso turns first, the weapon lags behind it and
/// whips through the aim, wraps around the left shoulder, then comes back over the head to the stance.
/// </summary>
internal struct WeaponSwing
{
	internal const float MaximumDuration = 0.6f;
	/// <summary>Fraction of the swing at which the weapon crosses the aim.</summary>
	internal const float ContactTime = 0.27f;
	/// <summary>Fraction of the swing at which the follow-through ends.</summary>
	internal const float FollowThroughTime = 0.5f;

	internal static readonly MeleePose Stance = Pose(
		grip: new Vector3(7f, -9f, 15f),
		torsoYaw: -35f,
		weaponYaw: -140f,
		weaponPitch: 50f
	);

	private static readonly float[] KeyTimes = { 0f, 0.07f, 0.19f, ContactTime, 0.35f, FollowThroughTime, 0.6f, 0.8f, 1f };
	private static readonly MeleePose[] Keys =
	{
		Stance,
		// Load back.
		Pose(
			grip: new Vector3(5f, -11f, 16f),
			torsoYaw: -45f,
			weaponYaw: -155f,
			weaponPitch: 50f
		),
		// The torso is already turning while the weapon still trails.
		Pose(
			grip: new Vector3(14f, -7f, 13f),
			torsoYaw: 0f,
			weaponYaw: -95f,
			weaponPitch: 14f
		),
		// Contact, with the arms extended.
		Pose(
			grip: new Vector3(18f, 1f, 11f),
			torsoYaw: 22f,
			weaponYaw: 0f,
			weaponPitch: 0f
		),
		Pose(
			grip: new Vector3(14f, 10f, 13f),
			torsoYaw: 42f,
			weaponYaw: 85f,
			weaponPitch: 8f
		),
		// Follow through around the left shoulder.
		Pose(
			grip: new Vector3(6f, 13f, 17f),
			torsoYaw: 58f,
			weaponYaw: 160f,
			weaponPitch: 32f
		),
		Pose(
			grip: new Vector3(6f, 13f, 17f),
			torsoYaw: 56f,
			weaponYaw: 168f,
			weaponPitch: 38f
		),
		// Back over the head.
		Pose(
			grip: new Vector3(13f, 1f, 18f),
			torsoYaw: 5f,
			weaponYaw: 190f,
			weaponPitch: 80f
		),
		// The stance again, one full turn later.
		Pose(
			grip: Stance.Grip,
			torsoYaw: Stance.TorsoYaw,
			weaponYaw: Stance.WeaponYaw + 360f,
			weaponPitch: Stance.WeaponPitch
		)
	};

	private float _startTime;
	private float _duration;
	private MeleePose _startPose;

	/// <summary>Starts from the current pose and fits the attack interval, so fast swings never pop.</summary>
	public void Start(float time, float attackInterval)
	{
		var pose = At(time);
		_startPose = Pose(
			grip: pose.Grip,
			torsoYaw: pose.TorsoYaw,
			// The nearest equivalent angle, so an interrupted return does not spin the long way around.
			weaponYaw: Stance.WeaponYaw + MathF.IEEERemainder(pose.WeaponYaw - Stance.WeaponYaw, 360f),
			weaponPitch: pose.WeaponPitch
		);
		_startTime = time;
		_duration = MathF.Min(MaximumDuration, attackInterval);
	}

	public readonly MeleePose At(float time)
	{
		if (_duration <= 0f)
		{
			return Stance;
		}

		var progress = MathF.Max(0f, time - _startTime) / _duration;
		return progress >= 1f ? Stance : Evaluate(progress: progress, startPose: _startPose);
	}

	/// <summary>Pose at a fraction of a swing that began in <paramref name="startPose"/>.</summary>
	internal static MeleePose Evaluate(float progress, MeleePose startPose)
	{
		var index = 0;
		while (index < KeyTimes.Length - 2 && progress >= KeyTimes[index + 1])
		{
			index++;
		}

		return Pose(
			grip: new Vector3(
				x: Interpolate(pose => pose.Grip.x),
				y: Interpolate(pose => pose.Grip.y),
				z: Interpolate(pose => pose.Grip.z)
			),
			torsoYaw: Interpolate(pose => pose.TorsoYaw),
			weaponYaw: Interpolate(pose => pose.WeaponYaw),
			weaponPitch: Interpolate(pose => pose.WeaponPitch)
		);

		float Interpolate(Func<MeleePose, float> channel)
		{
			var length = KeyTimes[index + 1] - KeyTimes[index];
			var fraction = Math.Clamp((progress - KeyTimes[index]) / length, 0f, 1f);
			var squared = fraction * fraction;
			var cubed = squared * fraction;
			var from = Value(key: index, channel: channel);
			var to = Value(key: index + 1, channel: channel);
			var fromTangent = Tangent(key: index, channel: channel) * length;
			var toTangent = Tangent(key: index + 1, channel: channel) * length;
			return from * (2f * cubed - 3f * squared + 1f)
				+ to * (3f * squared - 2f * cubed)
				+ fromTangent * (cubed - 2f * squared + fraction)
				+ toTangent * (cubed - squared);
		}

		// Carries speed through each key, but settles wherever the motion turns around so it never overshoots.
		float Tangent(int key, Func<MeleePose, float> channel)
		{
			if (key == 0 || key == KeyTimes.Length - 1)
			{
				return 0f;
			}

			var before = Slope(key: key - 1, channel: channel);
			var after = Slope(key: key, channel: channel);
			return before * after <= 0f ? 0f : 2f * before * after / (before + after);
		}

		float Slope(int key, Func<MeleePose, float> channel)
		{
			var change = Value(key: key + 1, channel: channel) - Value(key: key, channel: channel);
			return change / (KeyTimes[key + 1] - KeyTimes[key]);
		}

		float Value(int key, Func<MeleePose, float> channel)
		{
			return channel(key == 0 ? startPose : Keys[key]);
		}
	}

	private static MeleePose Pose(
		Vector3 grip,
		float torsoYaw,
		float weaponYaw,
		float weaponPitch
	)
	{
		return new MeleePose
		{
			Grip = grip,
			TorsoYaw = torsoYaw,
			WeaponYaw = weaponYaw,
			WeaponPitch = weaponPitch
		};
	}
}

using System;
using Sandbox;

/// <summary>Bends the aimed upper body into a <see cref="MeleePose"/>, keeping both hands on the weapon.</summary>
internal sealed class MeleeUpperBody
{
	// The lower spine turns less than the shoulders, and the head keeps watching the target.
	private const float LowerSpineShare = 0.5f;
	private const float HeadShare = 0.25f;

	private sealed class Arm
	{
		public int Upper;
		public int Lower;
		public int Hand;
		public float Side;
	}

	private readonly List<Arm> _arms = new();
	private readonly HashSet<int> _handBones = new();
	private readonly HashSet<int> _headBones = new();
	private int _lowerSpine;
	private int _neck;

	/// <summary>Returns false when the model lacks the arm bones a melee pose needs.</summary>
	public bool Initialize(BoneCollection bones, IReadOnlyList<BoneCollection.Bone> upperBodyBones)
	{
		_arms.Clear();
		_handBones.Clear();
		_headBones.Clear();
		if (bones.GetBone("neck_01") is not { } neck)
		{
			return false;
		}

		_neck = neck.Index;
		_lowerSpine = upperBodyBones[0].Index;
		foreach (var (suffix, side) in new[] { ("l", 1f), ("r", -1f) })
		{
			if (bones.GetBone($"upperarm_{suffix}") is not { } upper
				|| bones.GetBone($"lowerarm_{suffix}") is not { } lower
				|| bones.GetBone($"hand_{suffix}") is not { } hand)
			{
				return false;
			}

			_arms.Add(new Arm
			{
				Upper = upper.Index,
				Lower = lower.Index,
				Hand = hand.Index,
				Side = side
			});
		}

		// Parents come before their children.
		foreach (var bone in upperBodyBones)
		{
			var parent = bone.Parent?.Index ?? -1;
			if (_arms.Any(arm => arm.Hand == bone.Index) || _handBones.Contains(parent))
			{
				_handBones.Add(bone.Index);
			}

			if (bone.Index == _neck || _headBones.Contains(parent))
			{
				_headBones.Add(bone.Index);
			}
		}

		return true;
	}

	/// <summary>Where the pose moves the attachment that holds the weapon.</summary>
	public static Transform MoveGrip(
		Transform grip,
		Vector3 spinePosition,
		Rotation aimRotation,
		MeleePose pose
	)
	{
		var turn = Rotation.FromYaw(pose.WeaponYaw) * Rotation.FromPitch(-pose.WeaponPitch);
		return grip with
		{
			Position = spinePosition + aimRotation * pose.Grip,
			Rotation = aimRotation * turn * aimRotation.Inverse * grip.Rotation
		};
	}

	/// <summary>Replaces the aimed bone transforms with the posed ones.</summary>
	public void Apply(
		Dictionary<int, Transform> bones,
		Transform grip,
		Rotation aimRotation,
		MeleePose pose
	)
	{
		var spinePosition = bones[_lowerSpine].Position;
		var movedGrip = MoveGrip(
			grip: grip,
			spinePosition: spinePosition,
			aimRotation: aimRotation,
			pose: pose
		);
		var gripTurn = movedGrip.Rotation * grip.Rotation.Inverse;
		var shoulderTurn = Rotation.FromYaw(pose.TorsoYaw);
		var headTurn = Rotation.FromYaw(pose.TorsoYaw * HeadShare);
		var neckPosition = bones[_neck].Position;
		var movedNeckPosition = spinePosition + shoulderTurn * (neckPosition - spinePosition);
		var forearms = _arms
			.Select(arm => shoulderTurn * (bones[arm.Hand].Position - bones[arm.Lower].Position))
			.ToArray();
		foreach (var index in bones.Keys.ToArray())
		{
			var bone = bones[index];
			if (_handBones.Contains(index))
			{
				bones[index] = Move(
					bone: bone,
					from: grip.Position,
					to: movedGrip.Position,
					turn: gripTurn
				);
			}
			else if (_headBones.Contains(index))
			{
				bones[index] = Move(
					bone: bone,
					from: neckPosition,
					to: movedNeckPosition,
					turn: headTurn
				);
			}
			else
			{
				bones[index] = Move(
					bone: bone,
					from: spinePosition,
					to: spinePosition,
					turn: index == _lowerSpine ? Rotation.FromYaw(pose.TorsoYaw * LowerSpineShare) : shoulderTurn
				);
			}
		}

		for (var i = 0; i < _arms.Count; i++)
		{
			var elbowDirection = new Vector3(
				x: -0.4f,
				y: _arms[i].Side * 0.6f,
				z: -0.7f
			);
			BendArm(
				bones: bones,
				arm: _arms[i],
				forearm: forearms[i],
				elbowDirection: shoulderTurn * aimRotation * elbowDirection
			);
		}
	}

	private static Transform Move(
		Transform bone,
		Vector3 from,
		Vector3 to,
		Rotation turn
	)
	{
		return bone with
		{
			Position = to + turn * (bone.Position - from),
			Rotation = turn * bone.Rotation
		};
	}

	// Two-bone solve: the shoulder and hand stay fixed, and the elbow bends toward the given direction.
	private static void BendArm(
		Dictionary<int, Transform> bones,
		Arm arm,
		Vector3 forearm,
		Vector3 elbowDirection
	)
	{
		var upper = bones[arm.Upper];
		var lower = bones[arm.Lower];
		var hand = bones[arm.Hand];
		var upperArm = lower.Position - upper.Position;
		var upperLength = upperArm.Length;
		var lowerLength = forearm.Length;
		var reach = hand.Position - upper.Position;
		var direction = reach.Normal;
		var distance = Math.Clamp(reach.Length, MathF.Abs(upperLength - lowerLength) + 0.1f, upperLength + lowerLength);
		// Distance from the shoulder to the point on the reach line that is level with the elbow.
		var along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2f * distance);
		var bend = MathF.Sqrt(MathF.Max(0f, upperLength * upperLength - along * along));
		var sideways = (elbowDirection - direction * elbowDirection.Dot(direction)).Normal;
		var elbow = upper.Position + direction * along + sideways * bend;
		var upperTurn = Rotation.FromToRotation(upperArm.Normal, (elbow - upper.Position).Normal);
		var lowerTurn = Rotation.FromToRotation(forearm.Normal, (hand.Position - elbow).Normal);
		bones[arm.Upper] = upper with { Rotation = upperTurn * upper.Rotation };
		bones[arm.Lower] = lower with
		{
			Position = elbow,
			Rotation = lowerTurn * lower.Rotation
		};
	}
}

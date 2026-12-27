using Sandbox;

/// <summary>
/// Local-only arm flailing layered over the falling sequence while an enemy is lowered by the UFO beam.
/// Models without arm bones keep their authored falling sequence.
/// </summary>
public sealed class GameEnemyFlail : Component
{
	/// <summary>0 keeps the animated arm pose and 1 flails fully.</summary>
	public float Weight { get; set; } = 1f;

	private readonly List<Arm> _arms = new();
	private Model _model;
	private float _phase;

	private sealed class Arm
	{
		public bool IsLeft { get; init; }
		public BoneCollection.Bone Upper { get; init; }
		public BoneCollection.Bone Lower { get; init; }
		public List<BoneCollection.Bone> UpperBones { get; init; }
		public HashSet<int> LowerBones { get; init; }
	}

	protected override void OnStart()
	{
		_phase = (GameObject.Id.GetHashCode() & 0xFFFF) / 65535f * System.MathF.PI * 2f;
	}

	protected override void OnPreRender()
	{
		var renderer = GetComponent<GameEnemy>()?.Controller?.Renderer;
		if (!renderer.IsValid() || !renderer.SceneModel.IsValid())
		{
			return;
		}

		if (_model != renderer.Model)
		{
			CacheArms(renderer.Model);
		}

		foreach (var arm in _arms)
		{
			PoseArm(renderer: renderer, arm: arm);
		}
	}

	private void CacheArms(Model model)
	{
		_model = model;
		_arms.Clear();
		foreach (var side in new[] { "L", "R" })
		{
			var upper = model.Bones.GetBone($"UpperArm_{side}");
			var lower = model.Bones.GetBone($"LowerArm_{side}");
			if (upper == null || lower == null)
			{
				continue;
			}

			var upperBones = WithDescendants(upper);
			var lowerBones = WithDescendants(lower);
			_arms.Add(new Arm
			{
				IsLeft = side == "L",
				Upper = upper,
				Lower = lower,
				UpperBones = upperBones,
				LowerBones = lowerBones.Select(bone => bone.Index).ToHashSet()
			});
		}
	}

	private static List<BoneCollection.Bone> WithDescendants(BoneCollection.Bone root)
	{
		var bones = new List<BoneCollection.Bone> { root };
		for (var index = 0; index < bones.Count; index++)
		{
			bones.AddRange(bones[index].Children);
		}

		return bones;
	}

	private void PoseArm(SkinnedModelRenderer renderer, Arm arm)
	{
		var upperBone = arm.Upper;
		var lowerBone = arm.Lower;
		if (!renderer.TryGetBoneTransformAnimation(in upperBone, out var shoulder)
			|| !renderer.TryGetBoneTransformAnimation(in lowerBone, out var elbow))
		{
			return;
		}

		var outward = shoulder.Position - renderer.WorldPosition;
		var direction = EnemyFlailMotion.ArmDirection(
			outward: outward,
			time: Time.Now,
			phase: _phase,
			isLeft: arm.IsLeft
		);
		var restingDirection = (elbow.Position - shoulder.Position).Normal;
		var fullRotation = Rotation.FromToRotation(restingDirection, direction);
		var upperRotation = Rotation.Slerp(
			a: Rotation.Identity,
			b: fullRotation,
			amount: Weight
		);
		var elbowPosition = shoulder.Position + upperRotation * (elbow.Position - shoulder.Position);
		var forearmDegrees = EnemyFlailMotion.ForearmDegrees(
			time: Time.Now,
			phase: _phase,
			isLeft: arm.IsLeft
		);
		var forearmAxis = Vector3.Cross(direction, Vector3.Up).Normal;
		var forearmRotation = Rotation.FromAxis(forearmAxis, forearmDegrees * Weight);
		foreach (var bone in arm.UpperBones)
		{
			var current = bone;
			if (!renderer.TryGetBoneTransformAnimation(in current, out var transform))
			{
				continue;
			}

			transform.Position = shoulder.Position + upperRotation * (transform.Position - shoulder.Position);
			transform.Rotation = upperRotation * transform.Rotation;
			if (arm.LowerBones.Contains(bone.Index))
			{
				transform.Position = elbowPosition + forearmRotation * (transform.Position - elbowPosition);
				transform.Rotation = forearmRotation * transform.Rotation;
			}

			renderer.SceneModel.SetBoneWorldTransform(bone.Index, transform);
		}
	}
}

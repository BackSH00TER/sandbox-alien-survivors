using System;
using System.Collections.Generic;
using Sandbox;

/// <summary>
/// Layers the stance for a player's lobby slot over the idle animation.
/// The host picks the slot; every client poses its own copy of the model.
/// </summary>
public sealed class LobbyPlayerPose : Component
{
	[Sync(SyncFlags.FromHost)] public int Slot { get; set; }

	/// <summary>World rotation of the player's lobby slot.</summary>
	[Sync(SyncFlags.FromHost)] public Rotation Facing { get; set; } = Rotation.Identity;

	private const float SwingSpeed = 6f;

	private Model _model;
	private Transform[] _pose;
	private Branch _torso;
	private Branch _head;
	private Branch _rightUpperArm;
	private Branch _rightLowerArm;
	private Branch _leftUpperArm;
	private Branch _leftLowerArm;
	private int _pelvis;

	private sealed class Branch
	{
		public int Root { get; init; }
		public int Tip { get; init; }
		public List<int> Bones { get; init; }
	}

	protected override void OnStart()
	{
		// PlayerController clears its owner's root rotation when enabled, and only the owner can put it back.
		if (!IsProxy)
		{
			WorldRotation = Facing;
		}
	}

	/// <summary>
	/// Poses the model and turns its head to the body-space look rotation.
	/// Call before rendering, once the renderer has its final rotation.
	/// </summary>
	public void Apply(SkinnedModelRenderer renderer, Rotation look)
	{
		if (!renderer.IsValid() || !renderer.SceneModel.IsValid())
		{
			return;
		}

		if (_model != renderer.Model)
		{
			CacheBones(renderer.Model);
		}

		if (_pose == null || !ReadAnimatedPose(renderer))
		{
			return;
		}

		var pose = LobbyPose.ForSlot(Slot);
		var swing = MathF.Sin(Time.Now * SwingSpeed) * pose.ForearmSwing;
		var torso = pose.Torso.ToRotation();
		// The head already moved with the torso, so undo that lean to aim it exactly.
		var head = look * Rotation.FromRoll(pose.HeadTilt) * torso.Inverse;
		RotateInBodySpace(branch: _torso, bodyRotation: torso);
		RotateInBodySpace(branch: _head, bodyRotation: head);
		PoseArm(
			arm: pose.RightArm,
			upper: _rightUpperArm,
			lower: _rightLowerArm,
			outward: WorldRotation.Right,
			swing: swing
		);
		PoseArm(
			arm: pose.LeftArm,
			upper: _leftUpperArm,
			lower: _leftLowerArm,
			outward: WorldRotation.Left,
			swing: swing
		);

		foreach (var bone in _torso.Bones)
		{
			renderer.SceneModel.SetBoneWorldTransform(bone, _pose[bone]);
		}
	}

	private void CacheBones(Model model)
	{
		_model = model;
		_pose = null;
		var pelvis = model?.Bones.GetBone("pelvis");
		_torso = FindBranch(root: "spine_01", tip: "spine_03");
		_head = FindBranch(root: "neck_01", tip: "Head");
		_rightUpperArm = FindBranch(root: "upperarm_r", tip: "lowerarm_r");
		_rightLowerArm = FindBranch(root: "lowerarm_r", tip: "hand_r");
		_leftUpperArm = FindBranch(root: "upperarm_l", tip: "lowerarm_l");
		_leftLowerArm = FindBranch(root: "lowerarm_l", tip: "hand_l");
		if (pelvis == null || _torso == null || _head == null
			|| _rightUpperArm == null || _rightLowerArm == null
			|| _leftUpperArm == null || _leftLowerArm == null)
		{
			Log.Error($"Lobby poses need the player skeleton, but '{model?.ResourcePath}' is missing bones.");
			return;
		}

		_pelvis = pelvis.Index;
		_pose = new Transform[model.BoneCount];
	}

	private Branch FindBranch(string root, string tip)
	{
		var rootBone = _model?.Bones.GetBone(root);
		var tipBone = _model?.Bones.GetBone(tip);
		if (rootBone == null || tipBone == null)
		{
			return null;
		}

		var bones = new List<BoneCollection.Bone> { rootBone };
		for (var index = 0; index < bones.Count; index++)
		{
			bones.AddRange(bones[index].Children);
		}

		return new Branch
		{
			Root = rootBone.Index,
			Tip = tipBone.Index,
			Bones = bones.ConvertAll(bone => bone.Index)
		};
	}

	/// <summary>
	/// Reads the unposed animation. Its transforms can lag the renderer's rotation, so they are
	/// re-anchored to the rendered pelvis, which poses never move.
	/// </summary>
	private bool ReadAnimatedPose(SkinnedModelRenderer renderer)
	{
		var pelvisBone = _model.Bones.AllBones[_pelvis];
		if (!renderer.TryGetBoneTransformAnimation(in pelvisBone, out var animatedPelvis))
		{
			return false;
		}

		var renderedPelvis = renderer.SceneModel.GetBoneWorldTransform(_pelvis);
		foreach (var index in _torso.Bones)
		{
			var bone = _model.Bones.AllBones[index];
			if (!renderer.TryGetBoneTransformAnimation(in bone, out var animated))
			{
				return false;
			}

			var local = animatedPelvis.ToLocal(animated);
			_pose[index] = renderedPelvis.ToWorld(local);
		}

		return true;
	}

	private void RotateInBodySpace(Branch branch, Rotation bodyRotation)
	{
		var rotation = WorldRotation * bodyRotation * WorldRotation.Inverse;
		Rotate(branch: branch, rotation: rotation);
	}

	private void PoseArm(
		LobbyArmPose arm,
		Branch upper,
		Branch lower,
		Vector3 outward,
		float swing
	)
	{
		if (arm == null)
		{
			return;
		}

		var upperDirection = ToWorldDirection(direction: arm.Upper, outward: outward);
		var lowerDirection = ToWorldDirection(direction: arm.Lower, outward: outward);
		var swingRotation = Rotation.FromAxis(WorldRotation.Forward, swing);
		Aim(branch: upper, direction: upperDirection);
		Aim(branch: lower, direction: swingRotation * lowerDirection);
	}

	private Vector3 ToWorldDirection(Vector3 direction, Vector3 outward)
	{
		var world = WorldRotation.Forward * direction.x + outward * direction.y + Vector3.Up * direction.z;
		return world.Normal;
	}

	private void Aim(Branch branch, Vector3 direction)
	{
		var current = (_pose[branch.Tip].Position - _pose[branch.Root].Position).Normal;
		var rotation = Rotation.FromToRotation(current, direction);
		Rotate(branch: branch, rotation: rotation);
	}

	private void Rotate(Branch branch, Rotation rotation)
	{
		var pivot = _pose[branch.Root].Position;
		foreach (var bone in branch.Bones)
		{
			var transform = _pose[bone];
			transform.Position = pivot + rotation * (transform.Position - pivot);
			transform.Rotation = rotation * transform.Rotation;
			_pose[bone] = transform;
		}
	}
}

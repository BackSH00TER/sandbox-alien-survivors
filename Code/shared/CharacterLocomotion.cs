using System;
using System.Linq;
using Sandbox;
using Sandbox.Animation;

public sealed class CharacterLocomotion : Component
{
	[Property, RequireComponent] public PlayerController Controller { get; set; }
	[Property] public bool DirectionalMovement { get; set; }
	public bool IsPlayingAttack { get; private set; }
	/// <summary>Plays the model's falling sequence instead of ground movement.</summary>
	public bool IsFalling { get; set; }

	private SkinnedModelRenderer _renderer;
	private GameEntity _armedEntity;
	private IGameArmedPawn _pawn;
	private Graph _playerGraph;
	private Vector2 _playerMovement;
	private float? _bodyYaw;
	private float _turnSpeed;
	private bool _missingAimAttachmentLogged;
	private readonly List<BoneCollection.Bone> _upperBodyBones = new();
	private readonly HashSet<int> _armBones = new();
	private WeaponRecoil _recoil;
	private WeaponSwing _swing;
	private readonly MeleeUpperBody _meleeUpperBody = new();
	private readonly Dictionary<int, Transform> _posedBones = new();
	private bool _canPoseMelee;
	private Vector3 _standingModelPosition;
	private bool _downedPoseApplied;

	// Kick at full recoil for a weapon with a strength of 1.
	private const float RecoilTorsoLean = 4f;
	private const float RecoilArmLift = 4f;
	private const float RecoilArmPush = 7f;

	// Slow motion, as if the UFO beam is holding the character up.
	private const float FallPlaybackRate = 0.4f;

	private static readonly (string Name, Vector2 Position)[] PlayerSequences =
	{
		("idle", new Vector2(0f, 0f)),
		("move_forward", new Vector2(1f, 0f)),
		("move_forward_left", new Vector2(1f, 1f)),
		("move_left", new Vector2(0f, 1f)),
		("move_back_left", new Vector2(-1f, 1f)),
		("move_back", new Vector2(-1f, 0f)),
		("move_back_right", new Vector2(-1f, -1f)),
		("move_right", new Vector2(0f, -1f)),
		("move_forward_right", new Vector2(1f, -1f))
	};

	protected override void OnStart()
	{
		_armedEntity = GetComponent<GameEntity>();
		_pawn = _armedEntity as IGameArmedPawn;
		if (Controller.IsValid() && Controller.Renderer.IsValid())
		{
			_standingModelPosition = Controller.Renderer.LocalPosition;
		}
	}

	protected override void OnUpdate()
	{
		if (!Controller.IsValid() || !Controller.Renderer.IsValid())
		{
			Log.Error("Character locomotion requires a player controller and skinned renderer.");
			Enabled = false;
			return;
		}

		var renderer = Controller.Renderer;
		// Dead players can temporarily have no scene model.
		if (!renderer.SceneModel.IsValid())
		{
			return;
		}

		if (_armedEntity is GameSurvivor { IsDowned: true })
		{
			ReleasePlayerGraph();
			_renderer = null;
			renderer.UseAnimGraph = false;
			if (!renderer.Sequence.SequenceNames.Contains("death"))
			{
				Log.Error("Downed survivors require the authored death pose.");
				Enabled = false;
				return;
			}

			renderer.Sequence.Name = "death";
			renderer.Sequence.Looping = false;
			renderer.Sequence.PlaybackRate = 0f;
			renderer.Sequence.TimeNormalized = 1f;
			_downedPoseApplied = true;
			return;
		}

		if (_downedPoseApplied)
		{
			renderer.LocalPosition = _standingModelPosition;
			_downedPoseApplied = false;
		}

		if (_renderer != renderer)
		{
			ReleasePlayerGraph();
			_renderer = renderer;
			if (DirectionalMovement && _armedEntity.IsValid() && _pawn != null)
			{
				if (!InitializePlayerGraph(renderer))
				{
					Enabled = false;
					return;
				}
			}
			else
			{
				renderer.UseAnimGraph = false;
				renderer.Sequence.Looping = !IsPlayingAttack;
				renderer.Sequence.Blending = true;
			}
		}

		var velocity = Controller.Velocity.WithZ(0f);
		if (_playerGraph != null)
		{
			UpdatePlayerBodyFacing(renderer);
			var facing = PlayerModelOrientation.ToGraphFacingRotation(renderer.WorldRotation);
			var localVelocity = facing.Inverse * velocity;
			var target = PlayerMovementBlend.Target(localVelocity);
			UpdateTurnSpeed(facing.Angles().yaw);
			if (target == Vector2.Zero && !_pawn.IsDead)
			{
				target = PlayerMovementBlend.TurnInPlaceTarget(_turnSpeed);
			}

			_playerMovement = PlayerMovementBlend.Smooth(
				current: _playerMovement,
				target: target,
				delta: Time.Delta
			);
			var aimWeight = _pawn.EquippedWeapon != null && !_pawn.IsDead ? 1f : 0f;
			if (!renderer.Animation.Parameters.TrySet("move_forward", _playerMovement.x)
				|| !renderer.Animation.Parameters.TrySet("move_left", _playerMovement.y)
				|| !renderer.Animation.Parameters.TrySet("aim", aimWeight))
			{
				Log.Error("Player animation graph is missing a movement or aim parameter.");
				Enabled = false;
			}

			return;
		}

		if (IsPlayingAttack)
		{
			if (!renderer.Sequence.IsFinished)
			{
				return;
			}

			CancelAttack();
		}

		var sequence = "idle";
		if (IsFalling)
		{
			sequence = "fall";
		}
		else if (velocity.LengthSquared > 25f)
		{
			if (DirectionalMovement)
			{
				var facing = PlayerModelOrientation.ToFacingRotation(renderer.WorldRotation);
				var localVelocity = facing.Inverse * velocity;
				sequence = DirectionalSequence(localVelocity);
			}
			else
			{
				sequence = "move";
			}
		}

		if (renderer.Sequence.Name == sequence)
		{
			return;
		}

		if (!renderer.Sequence.SequenceNames.Contains(sequence))
		{
			Log.Error($"Character model '{renderer.Model?.ResourcePath}' is missing locomotion sequence '{sequence}'.");
			Enabled = false;
			return;
		}

		renderer.Sequence.Name = sequence;
		renderer.Sequence.PlaybackRate = IsFalling ? FallPlaybackRate : 1f;
	}

	protected override void OnPreRender()
	{
		if (_armedEntity is GameSurvivor { IsDowned: true })
		{
			if (_downedPoseApplied)
			{
				var downedRenderer = Controller.Renderer;
				// Controller updates restore the standing origin before rendering. Align the animated
				// resting mesh, not the physics/nav feet, against the terrain-grounded root each frame.
				var poseBottom = downedRenderer.Bounds.Mins.z - downedRenderer.WorldPosition.z;
				var lift = 2f - poseBottom;
				downedRenderer.LocalPosition = _standingModelPosition + Vector3.Up * lift;
			}

			return;
		}

		if (!TryGetUpperBodyAim(out var spineTransform, out var torsoRotation))
		{
			return;
		}

		var renderer = Controller.Renderer;
		var meleeGrip = IsHoldingMelee ? GetAimedAttachment("hold_R") : null;
		_posedBones.Clear();
		foreach (var upperBodyBone in _upperBodyBones)
		{
			if (!renderer.TryGetBoneTransformAnimation(in upperBodyBone, out var animatedTransform))
			{
				continue;
			}

			var rotatedTransform = RotateUpperBodyTransform(
				transform: animatedTransform,
				spineTransform: spineTransform,
				torsoRotation: torsoRotation
			);
			if (meleeGrip.HasValue)
			{
				_posedBones[upperBodyBone.Index] = rotatedTransform;
				continue;
			}

			var isArm = _armBones.Contains(upperBodyBone.Index);
			rotatedTransform = ApplyRecoil(
				transform: rotatedTransform,
				spinePosition: spineTransform.Position,
				isArm: isArm
			);
			renderer.SceneModel.SetBoneWorldTransform(upperBodyBone.Index, rotatedTransform);
		}

		if (meleeGrip is not { } grip || _posedBones.Count != _upperBodyBones.Count)
		{
			return;
		}

		_meleeUpperBody.Apply(
			bones: _posedBones,
			grip: grip,
			aimRotation: Rotation.FromYaw(Controller.EyeAngles.yaw),
			pose: _swing.At(Time.Now)
		);
		foreach (var (index, transform) in _posedBones)
		{
			renderer.SceneModel.SetBoneWorldTransform(index, transform);
		}
	}

	private bool IsHoldingMelee => _canPoseMelee && _pawn != null && !_pawn.IsDead
		&& _pawn.EquippedWeapon?.Attack == GameWeaponAttack.Melee;

	/// <summary>Kicks the upper body back for a shot. Aiming ignores it, so accuracy is unaffected.</summary>
	public void PlayRecoil()
	{
		_recoil.Fire(Time.Now);
	}

	/// <summary>Sweeps the upper body and held weapon through a melee swing. Aiming ignores it.</summary>
	public void PlaySwing(float attackInterval)
	{
		_swing.Start(time: Time.Now, attackInterval: attackInterval);
	}

	/// <summary>Moves an aimed hand transform to where the current recoil or swing visibly puts it.</summary>
	public Transform ApplyHandRecoil(Transform transform)
	{
		if (!TryGetUpperBodyAim(out var spineTransform, out _))
		{
			return transform;
		}

		if (IsHoldingMelee)
		{
			return MeleeUpperBody.MoveGrip(
				grip: transform,
				spinePosition: spineTransform.Position,
				aimRotation: Rotation.FromYaw(Controller.EyeAngles.yaw),
				pose: _swing.At(Time.Now)
			);
		}

		return ApplyRecoil(
			transform: transform,
			spinePosition: spineTransform.Position,
			isArm: true
		);
	}

	private Transform ApplyRecoil(
		Transform transform,
		Vector3 spinePosition,
		bool isArm
	)
	{
		var amount = _recoil.Amount(Time.Now) * (_pawn.EquippedWeapon?.Recoil ?? 0f);
		if (amount <= 0f)
		{
			return transform;
		}

		var aimRotation = Rotation.FromYaw(Controller.EyeAngles.yaw);
		var lean = isArm ? RecoilTorsoLean + RecoilArmLift : RecoilTorsoLean;
		var kick = aimRotation * Rotation.FromPitch(-lean * amount) * aimRotation.Inverse;
		var pivot = new Transform(spinePosition);
		var kicked = RotateUpperBodyTransform(
			transform: transform,
			spineTransform: pivot,
			torsoRotation: kick
		);
		if (isArm)
		{
			kicked.Position -= aimRotation.Forward * RecoilArmPush * amount;
		}

		return kicked;
	}

	/// <summary>The attachment in the steady aiming pose, without recoil.</summary>
	public Transform? GetAimedAttachment(string name)
	{
		if (!Controller.IsValid() || !Controller.Renderer.IsValid())
		{
			return null;
		}

		var attachment = Controller.Renderer.GetAttachment(name);
		if (attachment is not { } transform)
		{
			return null;
		}

		if (_playerGraph == null)
		{
			return transform;
		}

		if (!TryGetUpperBodyAim(out var spineTransform, out var torsoRotation))
		{
			return null;
		}

		return RotateUpperBodyTransform(
			transform: transform,
			spineTransform: spineTransform,
			torsoRotation: torsoRotation
		);
	}

	private bool TryGetUpperBodyAim(out Transform spineTransform, out Rotation torsoRotation)
	{
		spineTransform = default;
		torsoRotation = Rotation.Identity;
		if (_playerGraph == null || !_armedEntity.IsValid() || _pawn == null
			|| !Controller.IsValid() || !Controller.Renderer.IsValid()
			|| !Controller.Renderer.SceneModel.IsValid()
			|| _upperBodyBones.Count == 0)
		{
			return false;
		}

		var renderer = Controller.Renderer;
		var spine = _upperBodyBones[0];
		if (!renderer.TryGetBoneTransformAnimation(in spine, out spineTransform))
		{
			return false;
		}

		var aimRotation = Rotation.FromYaw(Controller.EyeAngles.yaw);
		if (_pawn.EquippedWeapon != null && !_pawn.IsDead)
		{
			var attachment = renderer.GetAttachment("hold_R");
			if (attachment is not { } hand)
			{
				if (!_missingAimAttachmentLogged)
				{
					Log.Error("Player aiming requires a valid hold_R attachment.");
					_missingAimAttachmentLogged = true;
				}

				return false;
			}

			_missingAimAttachmentLogged = false;
			var weaponRotation = hand.Rotation * _pawn.EquippedWeapon.HoldOffset.Rotation;
			torsoRotation = PlayerModelOrientation.HeldWeaponAimCorrection(weaponRotation, aimRotation);
			return true;
		}

		var bodyFacing = PlayerModelOrientation.ToGraphFacingRotation(renderer.WorldRotation);
		var torsoYaw = (aimRotation * bodyFacing.Inverse).Angles().yaw;
		torsoRotation = Rotation.FromYaw(torsoYaw);
		return true;
	}

	private static Transform RotateUpperBodyTransform(
		Transform transform,
		Transform spineTransform,
		Rotation torsoRotation
	)
	{
		var offset = transform.Position - spineTransform.Position;
		return transform with
		{
			Position = spineTransform.Position + torsoRotation * offset,
			Rotation = torsoRotation * transform.Rotation
		};
	}

	public void PlayAttack()
	{
		var renderer = Controller?.Renderer;
		if (!renderer.IsValid() || !renderer.SceneModel.IsValid() || DirectionalMovement)
		{
			Log.Error("Enemy attacks require an active sequence-based character renderer.");
			return;
		}

		if (!renderer.Sequence.SequenceNames.Contains("attack"))
		{
			Log.Error($"Character model '{renderer.Model?.ResourcePath}' is missing its attack sequence.");
			return;
		}

		renderer.UseAnimGraph = false;
		renderer.Sequence.Blending = true;
		renderer.Sequence.Name = "attack";
		renderer.Sequence.Looping = false;
		renderer.Sequence.Time = 0f;
		IsPlayingAttack = true;
	}

	public void CancelAttack()
	{
		if (!IsPlayingAttack)
		{
			return;
		}

		IsPlayingAttack = false;
		var renderer = Controller?.Renderer;
		if (renderer.IsValid() && renderer.SceneModel.IsValid())
		{
			renderer.Sequence.Name = "idle";
			renderer.Sequence.Looping = true;
		}
	}

	private bool InitializePlayerGraph(SkinnedModelRenderer renderer)
	{
		const string skeletonPath = "models/players/model_player.skel";
		const string clipFolder = "models/players/animations/player_";
		var skeleton = Skeleton.Load(skeletonPath);
		if (!skeleton.IsValid() || skeleton.IsError || !skeleton.MaskNames.Contains("upper_body"))
		{
			Log.Error("Player animation requires a valid skeleton with an upper_body mask.");
			return false;
		}

		var builder = Graph.Builder.WithSkeleton(skeleton);
		var forward = builder.FloatParameter(
			name: "move_forward",
			min: -1f,
			max: 1f
		);
		var left = builder.FloatParameter(
			name: "move_left",
			min: -1f,
			max: 1f
		);
		var aimWeight = builder.FloatParameter(
			name: "aim",
			min: 0f,
			max: 1f
		);
		var clipSettings = new GraphBuilder.ClipSettings
		{
			Looping = true,
			Speed = 1f,
			SampleRootMotion = false
		};
		var movementBlend = builder.BlendSpace2D(
			parameterX: forward,
			parameterY: left,
			looping: true
		);
		foreach (var sequence in PlayerSequences)
		{
			var path = $"{clipFolder}{sequence.Name}.anim";
			var clip = Clip.Load(path);
			if (!clip.IsValid() || clip.IsError || clip.FrameCount <= 0)
			{
				Log.Error($"Player animation clip '{path}' is missing or invalid.");
				return false;
			}

			var pose = builder.Clip(clip, clipSettings);
			movementBlend.Add(sequence.Position, pose);
		}

		var aimPath = $"{clipFolder}aim.anim";
		var aimClip = Clip.Load(aimPath);
		if (!aimClip.IsValid() || aimClip.IsError || aimClip.FrameCount <= 0)
		{
			Log.Error($"Player animation clip '{aimPath}' is missing or invalid.");
			return false;
		}

		var aim = builder.Clip(aimClip, clipSettings);
		var layerSettings = new GraphBuilder.LayerSettings
		{
			Weight = aimWeight,
			BoneMask = builder.BoneMask("upper_body")
		};
		var layers = builder.Layers(movementBlend).AddLayer(aim, layerSettings);
		_playerGraph = builder.Create(layers, "player_locomotion_aim");
		if (!_playerGraph.IsValid() || _playerGraph.IsError)
		{
			Log.Error("Failed to create the player locomotion and aim animation graph.");
			return false;
		}

		renderer.Animation.Graph = _playerGraph;
		renderer.UseAnimGraph = true;
		CacheUpperBodyBones(renderer.Model?.Bones);
		return true;
	}

	private void UpdatePlayerBodyFacing(SkinnedModelRenderer renderer)
	{
		var aimFacing = Rotation.FromYaw(Controller.EyeAngles.yaw);
		renderer.WorldRotation = PlayerModelOrientation.UpdateGraphBodyRotation(
			modelRotation: renderer.WorldRotation,
			aimFacing: aimFacing,
			delta: Time.Delta
		);
	}

	private void UpdateTurnSpeed(float bodyYaw)
	{
		var yawChange = MathX.DeltaDegrees(_bodyYaw ?? bodyYaw, bodyYaw);
		_bodyYaw = bodyYaw;
		_turnSpeed = PlayerMovementBlend.SmoothTurnSpeed(
			current: _turnSpeed,
			yawChange: yawChange,
			delta: Time.Delta
		);
	}

	private void CacheUpperBodyBones(BoneCollection bones)
	{
		_upperBodyBones.Clear();
		_armBones.Clear();
		if (bones == null)
		{
			Log.Error("Player animation requires a bone collection for independent upper-body aiming.");
			return;
		}

		var spine = bones.GetBone("spine_01");
		if (spine is not { } upperBodyRoot)
		{
			Log.Error("Player animation requires a spine_01 bone for independent upper-body aiming.");
			return;
		}

		_upperBodyBones.Add(upperBodyRoot);
		for (var index = 0; index < _upperBodyBones.Count; index++)
		{
			var bone = _upperBodyBones[index];
			_upperBodyBones.AddRange(bone.Children);
			if (bone.Name is "clavicle_l" or "clavicle_r" || (bone.Parent is { } parent && _armBones.Contains(parent.Index)))
			{
				_armBones.Add(bone.Index);
			}
		}

		_canPoseMelee = _meleeUpperBody.Initialize(bones: bones, upperBodyBones: _upperBodyBones);
		if (!_canPoseMelee)
		{
			Log.Error("Melee weapons require neck, upper arm, lower arm and hand bones on the player model.");
		}
	}

	private void ReleasePlayerGraph()
	{
		if (_playerGraph == null)
		{
			return;
		}

		if (_renderer.IsValid() && _renderer.Animation.Graph == _playerGraph)
		{
			_renderer.Animation.Graph = null;
		}

		_playerGraph.Dispose();
		_playerGraph = null;
	}

	protected override void OnDisabled()
	{
		CancelAttack();
		ReleasePlayerGraph();
		_renderer = null;
		_playerMovement = Vector2.Zero;
		_bodyYaw = null;
		_turnSpeed = 0f;
		_upperBodyBones.Clear();
		_armBones.Clear();
		_recoil = default;
		_swing = default;
		_canPoseMelee = false;
	}

	private static string DirectionalSequence(Vector3 velocity)
	{
		const float diagonalThreshold = 0.41421356f;
		var forward = velocity.x;
		var left = velocity.y;
		if (MathF.Abs(left) < MathF.Abs(forward) * diagonalThreshold)
		{
			return forward >= 0f ? "move_forward" : "move_back";
		}

		if (MathF.Abs(forward) < MathF.Abs(left) * diagonalThreshold)
		{
			return left >= 0f ? "move_left" : "move_right";
		}

		if (forward >= 0f)
		{
			return left >= 0f ? "move_forward_left" : "move_forward_right";
		}

		return left >= 0f ? "move_back_left" : "move_back_right";
	}
}

using System;
using System.Linq;
using Sandbox;
using Sandbox.Animation;

public sealed class CharacterLocomotion : Component
{
	[Property, RequireComponent] public PlayerController Controller { get; set; }
	[Property] public bool DirectionalMovement { get; set; }
	public bool IsPlayingAttack { get; private set; }

	private SkinnedModelRenderer _renderer;
	private GamePlayer _player;
	private Graph _playerGraph;
	private Vector2 _playerMovement;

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
		_player = GetComponent<GamePlayer>();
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

		if (_renderer != renderer)
		{
			ReleasePlayerGraph();
			_renderer = renderer;
			if (DirectionalMovement && _player.IsValid())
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
			var facing = PlayerModelOrientation.ToGraphFacingRotation(renderer.WorldRotation);
			var localVelocity = facing.Inverse * velocity;
			var target = PlayerMovementBlend.Target(localVelocity);
			_playerMovement = PlayerMovementBlend.Smooth(
				current: _playerMovement,
				target: target,
				delta: Time.Delta
			);
			var aimWeight = _player.EquippedWeapon != null && !_player.IsDead ? 1f : 0f;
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
		if (velocity.LengthSquared > 25f)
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
		return true;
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

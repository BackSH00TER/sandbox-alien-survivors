using Sandbox;

public sealed class GamePlayerHeldWeaponModel : Component
{
	private GamePlayer _player;
	private GameEntity _entity;
	private IGameArmedPawn _pawn;
	private GameWeaponDefinition _weapon;
	private GameObject _model;
	private ModelRenderer _authoredRenderer;
	private Vector3 _muzzleOffset;
	// Where the weapon points before recoil, so the kick never moves shots or the cursor aim.
	private Transform _aimedTransform;
	private bool _missingAttachmentLogged;
	private bool _missingMuzzleLogged;
	private LineRenderer _laser;

	protected override void OnStart()
	{
		_player = GetComponent<GamePlayer>();
		_entity = GetComponent<GameEntity>();
		_pawn = _entity as IGameArmedPawn;
	}

	protected override void OnPreRender()
	{
		UpdateModel();
		var position = Vector3.Zero;
		var forward = Vector3.Zero;
		var aimDistance = 0f;
		if (!_player.IsValid() || _player.IsProxy || _player.IsDead || _player.IsRoundOver
			|| _player.EquippedWeapon == null || _player.EquippedWeapon.Attack == GameWeaponAttack.Melee
			|| !_player.TryGetShotTransform(
				origin: out position,
				forward: out forward,
				aimDistance: out aimDistance
			))
		{
			if (_laser.IsValid())
			{
				_laser.Enabled = false;
			}

			return;
		}

		if (!_laser.IsValid())
		{
			_laser = GameObject.AddComponent<LineRenderer>();
			_laser.Flags |= ComponentFlags.NotNetworked | ComponentFlags.NotSaved;
			_laser.UseVectorPoints = true;
			_laser.VectorPoints = new List<Vector3> { Vector3.Zero, Vector3.Zero, Vector3.Zero };
			_laser.Color = Color.Red;
			_laser.Opaque = false;
			_laser.Additive = true;
			_laser.CastShadows = false;
			_laser.Lighting = false;
		}

		_laser.Enabled = true;
		_laser.Width = _player.LaserWidth;
		// Start at the visibly recoiled muzzle while the rest of the laser stays steady.
		var localMuzzle = _aimedTransform.PointToLocal(position);
		_laser.VectorPoints[0] = _model.WorldTransform.PointToWorld(localMuzzle);
		// Follow the visible bullet: down to its collision path at the reticle, then level to the end of its range.
		var range = _player.EffectiveAttackRange;
		var bendDistance = System.MathF.Min(aimDistance, range);
		_laser.VectorPoints[1] = LaserPoint(bendDistance);
		_laser.VectorPoints[2] = LaserPoint(range);

		Vector3 LaserPoint(float distance)
		{
			var collisionHeight = _player.WorldPosition.z + GameWeaponProjectile.CollisionHeight;
			var visualHeight = PlayerAim.VisualHeight(
				muzzleHeight: position.z - collisionHeight,
				distance: distance,
				convergeDistance: aimDistance
			);
			var point = position + forward * distance;
			return point.WithZ(collisionHeight + visualHeight);
		}
	}

	private bool UpdateModel()
	{
		if (GameObject.IsDestroyed || !_entity.IsValid() || _pawn == null || !_pawn.Controller.Renderer.IsValid())
		{
			return false;
		}

		if (_weapon != _pawn.EquippedWeapon)
		{
			_weapon = _pawn.EquippedWeapon;
			if (_model.IsValid())
			{
				_model.Destroy();
			}

			_authoredRenderer = null;
			_missingMuzzleLogged = false;
			if (_weapon != null)
			{
				CreateModel();
			}
		}

		if (!_model.IsValid())
		{
			return false;
		}

		if (_pawn.IsDead || _entity is GameSurvivor { IsDowned: true } or GameSurvivor { IsPickupBoarded: true }
			or GamePlayer { IsInExtractionTransport: true })
		{
			_model.Enabled = false;
			return false;
		}

		var locomotion = _entity.GetComponent<CharacterLocomotion>();
		if (!locomotion.IsValid())
		{
			Log.Error("Held weapons require character locomotion for upper-body aiming.");
			Enabled = false;
			return false;
		}

		var hand = locomotion.GetAimedAttachment("hold_R");
		if (hand is not { } transform)
		{
			if (!_missingAttachmentLogged)
			{
				Log.Error("Held weapons require a valid hold_R attachment and upper-body aiming pose.");
				_missingAttachmentLogged = true;
			}
			_model.Enabled = false;
			return false;
		}

		_model.Enabled = true;
		transform.Scale = Vector3.One;
		_aimedTransform = transform.ToWorld(_weapon.HoldOffset);
		var recoiledHand = locomotion.ApplyHandRecoil(transform);
		_model.WorldTransform = recoiledHand.ToWorld(_weapon.HoldOffset);
		_missingAttachmentLogged = false;
		return true;
	}

	private void CreateModel()
	{
		_model = new GameObject(GameObject, true, "Held Weapon");
		_model.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		if (_weapon.WorldModel != null)
		{
			_authoredRenderer = _model.AddComponent<ModelRenderer>();
			_authoredRenderer.Model = _weapon.WorldModel;
			return;
		}

		if (_weapon.HoldType == Sandbox.Citizen.CitizenAnimationHelper.HoldTypes.Shotgun)
		{
			var metal = new Color(
				0.18f,
				0.2f,
				0.23f
			);
			var wood = new Color(
				0.35f,
				0.2f,
				0.1f
			);
			var receiverPosition = new Vector3(
				4f,
				0f,
				2f
			);
			var receiverSize = new Vector3(
				9f,
				2.5f,
				3f
			);
			AddPart(
				name: "Receiver",
				position: receiverPosition,
				size: receiverSize,
				color: metal
			);
			var barrelPosition = new Vector3(
				15f,
				0f,
				3f
			);
			var barrelSize = new Vector3(
				14f,
				1.2f,
				1.2f
			);
			AddPart(
				name: "Barrel",
				position: barrelPosition,
				size: barrelSize,
				color: metal
			);
			var magazinePosition = new Vector3(
				13f,
				0f,
				1.5f
			);
			var magazineSize = new Vector3(
				10f,
				1.1f,
				1.1f
			);
			AddPart(
				name: "Magazine Tube",
				position: magazinePosition,
				size: magazineSize,
				color: metal
			);
			var pumpPosition = new Vector3(
				11f,
				0f,
				1.5f
			);
			var pumpSize = new Vector3(
				5f,
				2f,
				2f
			);
			AddPart(
				name: "Pump",
				position: pumpPosition,
				size: pumpSize,
				color: wood
			);
			var stockNeckPosition = new Vector3(
				-3f,
				0f,
				1f
			);
			var stockNeckSize = new Vector3(
				5f,
				2f,
				2.5f
			);
			AddPart(
				name: "Stock Neck",
				position: stockNeckPosition,
				size: stockNeckSize,
				color: wood
			);
			var stockPosition = new Vector3(
				-8f,
				0f,
				0f
			);
			var stockSize = new Vector3(
				6f,
				2.5f,
				4f
			);
			AddPart(
				name: "Stock",
				position: stockPosition,
				size: stockSize,
				color: wood
			);
			_muzzleOffset = new Vector3(
				22f,
				0f,
				3f
			);
			return;
		}

		if (_weapon.HoldType == Sandbox.Citizen.CitizenAnimationHelper.HoldTypes.Rifle)
		{
			var color = new Color(0.2f, 0.35f, 0.45f);
			AddPart("Receiver", new Vector3(8f, 0f, 3f), new Vector3(20f, 4f, 5f), color);
			AddPart("Barrel", new Vector3(24f, 0f, 4f), new Vector3(12f, 2f, 2f), new Color(0.18f, 0.2f, 0.23f));
			_muzzleOffset = new Vector3(30f, 0f, 4f);
			AddPart("Stock", new Vector3(-8f, 0f, 1f), new Vector3(12f, 4f, 7f), color);
			AddPart("Grip", new Vector3(0f, 0f, -2f), new Vector3(3f, 3f, 6f), color);
			return;
		}

		// Simple silhouettes until authored world models are assigned.
		AddPart("Slide", new Vector3(3f, 0f, 3f), new Vector3(10f, 3f, 3f), new Color(0.18f, 0.2f, 0.23f));
		_muzzleOffset = new Vector3(8f, 0f, 3f);
		AddPart("Grip", new Vector3(-0.5f, 0f, -0.5f), new Vector3(3f, 2.5f, 6f), new Color(0.07f, 0.08f, 0.09f));
	}

	public bool TryGetMuzzlePosition(out Vector3 position)
	{
		position = default;
		if (!UpdateModel())
		{
			return false;
		}

		if (_authoredRenderer.IsValid())
		{
			if (_authoredRenderer.Model.Attachments.GetTransform("muzzle") is not { } muzzle)
			{
				if (!_missingMuzzleLogged)
				{
					Log.Error($"Weapon '{_weapon.ResourcePath}' requires a muzzle attachment on its world model.");
					_missingMuzzleLogged = true;
				}

				return false;
			}

			position = _aimedTransform.PointToWorld(muzzle.Position);
			return true;
		}

		position = _aimedTransform.PointToWorld(_muzzleOffset);
		return true;
	}

	private void AddPart(string name, Vector3 position, Vector3 size, Color color)
	{
		var part = new GameObject(_model, true, name);
		part.LocalPosition = position;
		part.LocalScale = size / 50f;
		var renderer = part.AddComponent<ModelRenderer>();
		renderer.Model = Model.Load("models/dev/box.vmdl");
		renderer.Tint = color;
	}

	protected override void OnDisabled()
	{
		if (_laser.IsValid())
		{
			_laser.Destroy();
		}

		if (_model.IsValid())
		{
			_model.Destroy();
		}

		_weapon = null;
	}
}

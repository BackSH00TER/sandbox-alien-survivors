using Sandbox;

/// <summary>Host-owned transport gun, using the same enemy-only projectile path as other allies.</summary>
public sealed class GameExtractionDoorGun : GameEntity
{
	[Sync(SyncFlags.FromHost)] public GameExtraction Extraction { get; private set; }
	[Sync(SyncFlags.FromHost)] public float Side { get; private set; }
	[Sync(SyncFlags.FromHost)] private Rotation Aim { get; set; }
	public override bool CanTakeDamage => false;
	public override bool CanBeTargetedByEnemies => false;
	private GameEnemy _target;
	private float _nextSearch;
	private float _nextShot;
	private GameObject _visual;
	private const float Range = 900f;

	internal static void Spawn(GameExtraction extraction, float side)
	{
		if (!Networking.IsHost || !extraction.IsValid() || side is not (-1f or 1f))
		{
			Log.Error("Transport guns require a host extraction controller and a valid side.");
			return;
		}

		var obj = new GameObject(
			parent: extraction.GameObject,
			enabled: true,
			name: "Pickup door gun"
		);
		obj.WorldPosition = extraction.LandingPosition + Vector3.Left * (side * 85f);
		var gun = obj.AddComponent<GameExtractionDoorGun>();
		gun.Extraction = extraction;
		gun.Side = side;
		var options = new NetworkSpawnOptions
		{
			OrphanedMode = NetworkOrphaned.Host,
			OwnerTransfer = OwnerTransfer.Fixed,
			AlwaysTransmit = true
		};
		if (!obj.NetworkSpawn(options))
		{
			obj.Destroy();
			Log.Error("Failed to network-spawn pickup door gun.");
		}
	}

	protected override void OnStart()
	{
		base.OnStart();
		_visual = new GameObject(
			parent: GameObject,
			enabled: true,
			name: "Door gun barrel"
		);
		_visual.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		_visual.LocalPosition = Vector3.Up * 88f;
		var renderer = _visual.AddComponent<ModelRenderer>();
		renderer.Model = Model.Load("models/sentry/mod_sentry_head.vmdl");
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if (!Extraction.IsValid())
		{
			return;
		}

		var visible = Extraction.Phase == ExtractionPhase.Boarding
			|| Extraction.Phase == ExtractionPhase.Inbound && Extraction.SecondsRemaining <= 1f;
		_visual.Enabled = visible;
		_visual.WorldRotation = Aim;
	}

	protected override void OnFixedUpdate()
	{
		if (!Networking.IsHost || IsProxy || !Extraction.IsValid()
			|| !Extraction.Manager.IsValid() || Extraction.Manager.State != GameState.InProgress
			|| !(Extraction.Phase == ExtractionPhase.Boarding
				|| Extraction.Phase == ExtractionPhase.Inbound && Extraction.SecondsRemaining <= 1f))
		{
			return;
		}

		if (Time.Now >= _nextSearch)
		{
			_nextSearch = Time.Now + 0.25f;
			_target = GameAlliedCombat.FindTarget(
				ally: this,
				range: Range,
				horizontalRange: true
			);
		}

		if (!_target.IsValid() || !_target.Active || !_target.CanTakeDamage || _target.Health <= 0f)
		{
			return;
		}

		var offset = (_target.WorldPosition - WorldPosition).WithZ(0f);
		if (offset.LengthSquared <= 1f || offset.LengthSquared > Range * Range)
		{
			return;
		}

		Aim = Rotation.LookAt(offset.Normal);
		if (Time.Now < _nextShot || !GameAlliedCombat.HasClearShot(ally: this, enemy: _target))
		{
			return;
		}

		_nextShot = Time.Now + 0.2f;
		var muzzle = WorldPosition + Vector3.Up * 88f;
		GameWeaponProjectile.SpawnAlly(
			shooter: this,
			position: muzzle,
			direction: offset.Normal,
			damage: 8f,
			speed: 1200f,
			radius: 2f,
			range: Range
		);
	}
}

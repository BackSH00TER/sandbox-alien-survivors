using Sandbox;

/// <summary>One host-owned kit per player; only the local preview is predicted.</summary>
public sealed class GameSentryDeployment : Component
{
	[Sync(SyncFlags.FromHost)] public bool HasKit { get; private set; }
	[Sync(SyncFlags.FromHost)] public int KitRevision { get; private set; }
	public bool IsPlacing { get; private set; }
	public bool PlacementValid { get; private set; }
	public Vector3 PlacementPosition { get; private set; }
	[Sync(SyncFlags.FromHost)] public string PlacementError { get; private set; }
	private GamePlayer _player;
	private GameObject _preview;
	private ModelRenderer[] _previewRenderers;

	protected override void OnStart()
	{
		_player = GetComponent<GamePlayer>();
	}

	public bool AddKit()
	{
		if (!Networking.IsHost || !CanDeploy() || HasKit || KitRevision == int.MaxValue)
		{
			Log.Warning("Rejected a sentry kit grant without host authority, capacity or an active player.");
			return false;
		}

		HasKit = true;
		KitRevision++;
		PlacementError = "";
		return true;
	}

	private bool CanDeploy()
	{
		_player ??= GetComponent<GamePlayer>();
		if (!_player.IsValid() || !_player.Active || _player.IsDead || _player.IsRoundOver)
		{
			return false;
		}

		var manager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		return manager.IsValid() && manager.State == GameState.InProgress;
	}

	/// <summary>Called by the owning player before its normal Use/auto-fire handling.</summary>
	public void UpdateInput()
	{
		if (IsProxy)
		{
			return;
		}

		if (!HasKit || !CanDeploy()
			|| GameDebugPanel.IsEnabled || GamePauseMenu.IsOpen || Game.IsPaused)
		{
			CancelPreview();
			return;
		}

		var togglePlacement = Input.Pressed("DeploySentry")
			|| (_player.PendingModifierChoices <= 0 && Input.Pressed("Reload"));
		if (togglePlacement)
		{
			IsPlacing = !IsPlacing;
		}

		if (!IsPlacing)
		{
			CancelPreview();
			return;
		}

		var camera = Scene.Camera;
		if (!camera.IsValid())
		{
			CancelPreview();
			return;
		}

		var forward = Rotation.FromYaw(_player.Controller.EyeAngles.yaw).Forward;
		var cursor = _player.WorldPosition + forward * 144f;
		var hasPoint = true;
		if (!ControllerInput.IsActive)
		{
			var ray = camera.ScreenPixelToRay(Mouse.Position);
			hasPoint = PlayerAim.TryGetPoint(
				rayOrigin: ray.Position,
				rayDirection: ray.Forward,
				height: _player.WorldPosition.z,
				point: out cursor
			);
		}
		var ground = Vector3.Zero;
		PlacementValid = hasPoint && TryFindPlacement(cursor, out ground);
		PlacementPosition = PlacementValid ? ground : cursor;
		EnsurePreview();
		_preview.WorldPosition = PlacementPosition;
		var tint = PlacementValid
			? new Color(
				r: 0.1f,
				g: 1f,
				b: 0.4f,
				a: 0.5f
			)
			: new Color(
				r: 1f,
				g: 0.15f,
				b: 0.1f,
				a: 0.5f
			);
		foreach (var renderer in _previewRenderers)
		{
			renderer.Tint = tint;
		}

		if (Input.Pressed("Use") && PlacementValid)
		{
			RequestPlacement(PlacementPosition, KitRevision);
		}
	}

	private void EnsurePreview()
	{
		if (_preview.IsValid())
		{
			return;
		}

		_preview = new GameObject(true, "Sentry Placement Preview");
		_preview.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		_previewRenderers = new[]
		{
			GameSentry.CreateBase(parent: _preview),
			GameSentry.CreateHead(parent: _preview)
		};
		// A plain white see-through surface lets the whole sentry take on the green or red placement tint.
		var surface = Material.Load("materials/mat_sentry_preview.vmat");
		foreach (var renderer in _previewRenderers)
		{
			renderer.MaterialOverride = surface;
		}
	}

	public bool TryFindPlacement(Vector3 requested, out Vector3 ground)
	{
		ground = default;
		if (!CanDeploy() || !SentryRules.IsWithinReach(_player.WorldPosition, requested))
		{
			return false;
		}

		var trace = Scene.Trace.FromTo(requested + Vector3.Up * 48f, requested - Vector3.Up * 96f)
			.IgnoreGameObjectHierarchy(_player.GameObject)
			.Run();
		if (!SentryRules.IsSupported(
			hit: trace.Hit,
			startedSolid: trace.StartedSolid,
			normal: trace.Normal,
			heightDifference: 0f
		))
		{
			return false;
		}
		if (trace.GameObject.IsValid() && trace.GameObject.GetComponentInParent<GameEntity>().IsValid())
		{
			return false;
		}

		ground = trace.EndPosition;
		if (!SentryRules.IsWithinReach(_player.WorldPosition, ground))
		{
			return false;
		}

		// Check the whole footprint, not just its center, so ledges cannot support floating turrets.
		foreach (var corner in new[] { Vector3.Forward + Vector3.Left, Vector3.Forward + Vector3.Right,
			Vector3.Backward + Vector3.Left, Vector3.Backward + Vector3.Right })
		{
			var point = ground + corner * SentryRules.FootprintRadius;
			var support = Scene.Trace.FromTo(point + Vector3.Up * 8f, point - Vector3.Up * 8f).Run();
			if (!SentryRules.IsSupported(
				hit: support.Hit,
				startedSolid: support.StartedSolid,
				normal: support.Normal,
				heightDifference: support.EndPosition.z - ground.z
			))
			{
				return false;
			}
		}

		var height = Vector3.Up * GameWeaponProjectile.CollisionHeight;
		var sight = Scene.Trace.FromTo(_player.WorldPosition + height, ground + height)
			.IgnoreGameObjectHierarchy(_player.GameObject)
			.Run();
		if (sight.Hit || sight.StartedSolid)
		{
			return false;
		}

		var minimum = new Vector3(
			x: -SentryRules.FootprintRadius,
			y: -SentryRules.FootprintRadius,
			z: 2f
		);
		var maximum = new Vector3(
			x: SentryRules.FootprintRadius,
			y: SentryRules.FootprintRadius,
			z: 48f
		);
		var bounds = new BBox(minimum, maximum);
		var clearance = Scene.Trace.Box(
			bbox: bounds,
			from: ground,
			to: ground
		).Run();
		return !clearance.Hit && !clearance.StartedSolid;
	}

	[Rpc.Host(NetFlags.OwnerOnly)]
	public void RequestPlacement(Vector3 requested, int revision)
	{
		if (!Networking.IsHost || !HasKit || revision != KitRevision
			|| !TryFindPlacement(requested, out var ground))
		{
			PlacementError = "Placement rejected. Choose clear, level ground nearby.";
			Log.Warning("Rejected an unavailable, stale or invalid sentry placement.");
			return;
		}

		var sentry = GameSentry.Spawn(ground, _player);
		if (!sentry.IsValid())
		{
			PlacementError = "Sentry could not spawn. Kit retained.";
			return;
		}

		HasKit = false;
		PlacementError = "";
	}

	private void CancelPreview()
	{
		IsPlacing = false;
		PlacementValid = false;
		if (_preview.IsValid())
		{
			_preview.Destroy();
			_preview = null;
		}
	}

	protected override void OnUpdate()
	{
		if (!IsProxy && (!HasKit || !CanDeploy()))
		{
			CancelPreview();
		}
	}

	protected override void OnDisabled()
	{
		CancelPreview();
	}

	protected override void OnDestroy()
	{
		CancelPreview();
	}
}

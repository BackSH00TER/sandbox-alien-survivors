using Sandbox;

/// <summary>Two opt-in miniboss attacks on the existing enemy body. Models and tints are temporary art.</summary>
public sealed class GameMinibossAttack : Component
{
	[Property, Sync(SyncFlags.FromHost)] public MinibossAttackKind Kind { get; set; }
	[Sync(SyncFlags.FromHost)] public bool IsCharging { get; private set; }
	[Sync(SyncFlags.FromHost)] public Vector3 AttackOrigin { get; private set; }
	[Sync(SyncFlags.FromHost)] public Vector3 AttackDirection { get; private set; }
	[Sync(SyncFlags.FromHost)] public float ImpactAt { get; private set; }
	[Sync(SyncFlags.FromHost)] private float RecoverUntil { get; set; }
	[Sync(SyncFlags.FromHost)] private float NextAttackAt { get; set; }
	private GameEnemy _enemy;
	private GameObject _warning;
	private readonly List<LineRenderer> _lines = new();

	protected override void OnStart()
	{
		_enemy = GetComponent<GameEnemy>();
		if (!_enemy.IsValid() || !System.Enum.IsDefined(Kind))
		{
			Log.Error("Miniboss attacks require an enemy and a known attack kind.");
			Enabled = false;
			return;
		}

		if (Networking.IsHost && !IsProxy)
		{
			NextAttackAt = Time.Now + 2f;
		}

		var tint = new Color(
			r: 1f,
			g: 0.4f,
			b: 0.08f
		);
		if (Kind == MinibossAttackKind.FanVolley)
		{
			tint = new Color(
				r: 0.1f,
				g: 0.85f,
				b: 1f
			);
		}

		foreach (var renderer in GameObject.GetComponentsInChildren<SkinnedModelRenderer>())
		{
			renderer.Tint = tint;
		}

		_warning = new GameObject(
			parent: GameObject,
			enabled: false,
			name: "Miniboss Attack Warning"
		);
		_warning.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		var lineCount = Kind == MinibossAttackKind.Groundburst ? 2 : 3;
		var pointCount = Kind == MinibossAttackKind.Groundburst ? 65 : 2;
		for (var i = 0; i < lineCount; i++)
		{
			var line = _warning.AddComponent<LineRenderer>();
			line.UseVectorPoints = true;
			line.VectorPoints = new List<Vector3>();
			for (var point = 0; point < pointCount; point++)
			{
				line.VectorPoints.Add(Vector3.Zero);
			}

			line.Width = 4f;
			line.Color = tint;
			line.Lighting = false;
			line.CastShadows = false;
			line.Opaque = false;
			line.Additive = true;
			_lines.Add(line);
		}
	}

	/// <summary>Called only by the host enemy's combat loop, after descent, round and stagger gates.</summary>
	internal bool TryAttack(Component target)
	{
		if (!Networking.IsHost || IsProxy)
		{
			Log.Error("Miniboss combat must run on the host.");
			return false;
		}

		if (IsCharging)
		{
			if (Time.Now >= ImpactAt)
			{
				// Commit before damage: killing a target may run other lifecycle callbacks.
				IsCharging = false;
				RecoverUntil = Time.Now + MinibossAttackRules.RecoverySeconds;
				NextAttackAt = RecoverUntil + MinibossAttackRules.CooldownSeconds;
				Fire();
			}

			return true;
		}

		if (Time.Now < RecoverUntil)
		{
			return true;
		}

		if (Time.Now < NextAttackAt || !target.IsValid())
		{
			return false;
		}

		var player = target.GetComponent<GamePlayer>();
		if (!player.IsValid())
		{
			return false;
		}

		var offset = target.WorldPosition - WorldPosition;
		if (offset.LengthSquared > MinibossAttackRules.CastRange * MinibossAttackRules.CastRange)
		{
			return false;
		}

		var horizontal = offset.WithZ(0f);
		AttackDirection = horizontal.LengthSquared > 0.001f ? horizontal.Normal : Vector3.Forward;
		AttackOrigin = Kind == MinibossAttackKind.Groundburst ? target.WorldPosition : WorldPosition;
		ImpactAt = Time.Now + MinibossAttackRules.WindupSeconds;
		IsCharging = true;
		return true;
	}

	internal void Cancel()
	{
		if (!Networking.IsHost || IsProxy)
		{
			return;
		}

		IsCharging = false;
		RecoverUntil = 0f;
		NextAttackAt = System.MathF.Max(NextAttackAt, Time.Now + MinibossAttackRules.CooldownSeconds);
	}

	private Vector3 VolleyDirection(int index)
	{
		var yaw = MinibossAttackRules.VolleyYaw(index);
		return Rotation.FromYaw(yaw) * AttackDirection;
	}

	private void Fire()
	{
		if (Kind == MinibossAttackKind.FanVolley)
		{
			var origin = AttackOrigin + Vector3.Up * GameWeaponProjectile.CollisionHeight;
			for (var i = 0; i < 3; i++)
			{
				var direction = VolleyDirection(i);
				GameWeaponProjectile.SpawnEnemy(
					shooter: _enemy,
					position: origin,
					direction: direction,
					damage: 8f,
					speed: MinibossAttackRules.VolleySpeed,
					radius: 6f,
					range: MinibossAttackRules.VolleyRange
				);
			}

			return;
		}

		GameSounds.Broadcast(path: GameSounds.BossSlam, position: AttackOrigin);
		var center = AttackOrigin + Vector3.Up * GameWeaponProjectile.CollisionHeight;
		var players = Scene.GetAllComponents<GamePlayer>().ToArray();
		var traceBuilder = Scene.Trace.IgnoreGameObjectHierarchy(GameObject);
		foreach (var entity in Scene.GetAllComponents<GameEntity>())
		{
			traceBuilder = traceBuilder.IgnoreGameObjectHierarchy(entity.GameObject);
		}

		foreach (var player in players)
		{
			if (!player.IsValid() || !player.Active || !player.CanTakeDamage || player.Health <= 0f)
			{
				continue;
			}

			var offset = player.WorldPosition - AttackOrigin;
			var contains = MinibossAttackRules.ContainsBurst(
				horizontalDistanceSquared: offset.WithZ(0f).LengthSquared,
				heightDifference: offset.z,
				collisionHeight: GameWeaponProjectile.CollisionHeight
			);
			if (!contains)
			{
				continue;
			}

			var targetPosition = player.WorldPosition + Vector3.Up * GameWeaponProjectile.CollisionHeight;
			var trace = traceBuilder.FromTo(center, targetPosition).Run();
			if (trace.Hit || trace.StartedSolid)
			{
				continue;
			}

			var direction = offset.LengthSquared > 0.001f ? offset.Normal : Vector3.Up;
			player.TakeDamage(
				amount: 20f,
				hitDirection: direction,
				type: GameDamageType.Explosive,
				attacker: _enemy
			);
		}
	}

	protected override void OnUpdate()
	{
		if (!_warning.IsValid() || !_enemy.IsValid())
		{
			return;
		}

		var manager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		_warning.Enabled = _enemy.Active && _enemy.CanTakeDamage && IsCharging
			&& (!manager.IsValid() || manager.State == GameState.InProgress);
		if (!_warning.Enabled)
		{
			return;
		}

		var progress = (1f - (ImpactAt - Time.Now) / MinibossAttackRules.WindupSeconds).Clamp(0f, 1f);
		var center = AttackOrigin + Vector3.Up * 4f;
		if (Kind == MinibossAttackKind.FanVolley)
		{
			for (var i = 0; i < _lines.Count; i++)
			{
				var direction = VolleyDirection(i);
				_lines[i].VectorPoints[0] = center;
				_lines[i].VectorPoints[1] = center + direction * MinibossAttackRules.VolleyRange;
				_lines[i].Width = 2f + progress * 4f;
			}

			return;
		}

		for (var point = 0; point < _lines[0].VectorPoints.Count; point++)
		{
			var angle = point * (System.MathF.PI * 2f / 64f);
			var direction = new Vector3(
				x: System.MathF.Cos(angle),
				y: System.MathF.Sin(angle),
				z: 0f
			);
			var radius = direction * MinibossAttackRules.BurstRadius;
			_lines[0].VectorPoints[point] = center + radius;
			_lines[1].VectorPoints[point] = center + radius * progress;
		}
	}

	protected override void OnDisabled()
	{
		Cancel();
		if (_warning.IsValid())
		{
			_warning.Destroy();
		}
	}
}

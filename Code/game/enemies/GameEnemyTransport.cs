using Sandbox;

/// <summary>Replicated identity for one local UFO and up to four already-spawned passengers.</summary>
public sealed class GameEnemyTransport : Component
{
	[Sync(SyncFlags.FromHost)] public GameEnemySpawner Spawner { get; set; }
	[Sync(SyncFlags.FromHost)] public GameRoundState Round { get; set; }
	[Sync(SyncFlags.FromHost)] public Vector3 LandingPosition { get; set; }
	[Sync(SyncFlags.FromHost)] public NetList<GameEnemy> Passengers { get; private set; } = new();
	[Sync(SyncFlags.FromHost)] private TimeSince EndClock { get; set; }
	public float EndTime
	{
		get => Time.Now - EndClock.Relative;
		set => EndClock = Time.Now - value;
	}
	[Sync(SyncFlags.FromHost)] public float BeamHeight { get; set; }
	[Sync(SyncFlags.FromHost)] public float BeamDiameter { get; set; }
	private TractorBeamVisual _visual;
	private bool _departed;

	public bool CanAccept => !_departed && EnemyArrivalSchedule.CanAccept(
		count: Passengers.Count,
		endTime: EndTime,
		now: Time.Now
	);

	public float NextStart => EnemyArrivalSchedule.NextStart(
		count: Passengers.Count,
		endTime: EndTime,
		now: Time.Now
	);

	protected override void OnUpdate()
	{
		var manager = Scene.GetAllComponents<GameManager>().FirstOrDefault();
		var cancelled = manager.IsValid()
			&& (manager.State != GameState.InProgress || manager.Round != Round);
		if (cancelled || !Spawner.IsValid() || !Spawner.Active)
		{
			if (Networking.IsHost)
			{
				foreach (var passenger in Passengers)
				{
					if (passenger.IsValid() && passenger.ArrivalPending)
					{
						passenger.GameObject.Destroy();
					}
				}

				GameObject.Destroy();
			}

			ClearVisual();
			return;
		}

		if (!_visual.IsValid() && !_departed && Passengers.Count > 0)
		{
			_visual = TractorBeamVisual.Create(
				scene: Scene,
				height: BeamHeight,
				diameter: BeamDiameter
			);
		}

		var current = Passengers.FirstOrDefault(passenger => passenger.IsValid()
			&& passenger.ArrivalPending && Time.Now >= passenger.ArrivalStartTime);
		if (_visual.IsValid() && !_departed)
		{
			var progress = current.IsValid() ? current.ArrivalProgress : 1f;
			var first = Passengers.FirstOrDefault();
			var arrived = !first.IsValid() || first.ArrivalProgress >= 0.12f;
			_visual.Refresh(
				groundPosition: LandingPosition,
				progress: progress,
				keepShip: arrived,
				keepBeam: true
			);
		}

		if (Time.Now > EndTime + EnemyArrivalSchedule.BeamGap && !_departed)
		{
			_departed = true;
			if (_visual.IsValid())
			{
				_visual.Depart();
			}
		}

		if (Networking.IsHost && _departed && Time.Now > EndTime + 1f)
		{
			GameObject.Destroy();
		}
	}

	protected override void OnDisabled()
	{
		ClearVisual();
	}

	private void ClearVisual()
	{
		if (_visual.IsValid())
		{
			_visual.GameObject.Destroy();
		}
	}
}

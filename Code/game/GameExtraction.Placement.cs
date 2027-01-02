using Sandbox;
using Sandbox.Navigation;

public sealed partial class GameExtraction
{
	internal const string RelayCollisionTag = "extraction_relay";
	private GameObject _relayCollision;
	private bool _objectivePlacementFailureLogged;

	private void TryPlaceObjectives()
	{
		if (Manager.ElapsedSeconds < _nextPlacementAttempt)
		{
			return;
		}

		_nextPlacementAttempt = Manager.ElapsedSeconds + 2f;
		var player = Scene.GetAllComponents<GamePlayer>().FirstOrDefault(IsLiving);
		if (!player.IsValid() || !Scene.NavMesh.IsEnabled)
		{
			return;
		}

		if (!TryFindObjectivePosition(
			origin: RoundStartPosition,
			minimumDistance: MinimumObjectiveTravel,
			maximumDistance: MinimumObjectiveTravel + 900f,
			landing: false,
			position: out var relay
		))
		{
			LogObjectivePlacementFailure();
			return;
		}

		if (!TryFindObjectivePosition(
			origin: relay,
			minimumDistance: MinimumObjectiveTravel,
			maximumDistance: MinimumObjectiveTravel + 900f,
			landing: true,
			position: out var landing
		))
		{
			LogObjectivePlacementFailure();
			return;
		}

		if ((landing - RoundStartPosition).WithZ(0f).Length < MinimumSiteSeparation)
		{
			LogObjectivePlacementFailure();
			return;
		}

		RelayPosition = relay;
		LandingPosition = landing;
		ObjectivesPlaced = true;
		_objectivePlacementFailureLogged = false;
		CreateRelayCollision();
		Manager.RecordRoundMoment("Extraction objectives located — rescue survivors");
	}

	private void LogObjectivePlacementFailure()
	{
		if (!_objectivePlacementFailureLogged)
		{
			Log.Warning("Extraction requires separated, reachable relay and pickup sites on clear terrain; retrying placement.");
			_objectivePlacementFailureLogged = true;
		}
	}

	private void CreateRelayCollision()
	{
		_relayCollision = new GameObject(
			parent: GameObject,
			enabled: true,
			name: "Radio relay collision"
		);
		_relayCollision.WorldPosition = RelayPosition;
		_relayCollision.Tags.Add(RelayCollisionTag);
		var collider = _relayCollision.AddComponent<BoxCollider>();
		collider.Center = Vector3.Up * 28f;
		collider.Scale = new Vector3(
			x: 44f,
			y: 36f,
			z: 56f
		);
	}

	internal bool CanPlaceSurvivor(Vector3 position)
	{
		var existing = Scene.GetAllComponents<GameSurvivor>()
			.Where(survivor => survivor.Active && !survivor.IsDead)
			.Select(survivor => (survivor.WorldPosition - position).WithZ(0f).Length)
			.DefaultIfEmpty(float.MaxValue).Min();
		return ObjectivesPlaced && ExtractionRules.SeparatedSite(
			fromStart: (position - RoundStartPosition).WithZ(0f).Length,
			fromRelay: (position - RelayPosition).WithZ(0f).Length,
			fromPickup: (position - LandingPosition).WithZ(0f).Length,
			fromSurvivor: existing,
			minimumTravel: MinimumObjectiveTravel,
			minimumSeparation: MinimumSiteSeparation
		);
	}
	private bool TryFindObjectivePosition(
		Vector3 origin,
		float minimumDistance,
		float maximumDistance,
		bool landing,
		out Vector3 position
	)
	{
		position = default;
		var radius = landing ? System.MathF.Max(BoardingRadius + 30f, 270f) : 40f;
		var footprint = new BBox(
			mins: new Vector3(
				x: -radius,
				y: -radius,
				z: 4f
			),
			maxs: new Vector3(
				x: radius,
				y: radius,
				z: landing ? 900f : 170f
			)
		);
		for (var attempt = 0; attempt < 36; attempt++)
		{
			var angle = Game.Random.Float(0f, 360f);
			var distance = Game.Random.Float(minimumDistance, maximumDistance);
			var candidate = origin + Rotation.FromYaw(angle).Forward * distance;
			var path = Scene.NavMesh.CalculatePath(new CalculatePathRequest
			{
				Start = candidate,
				Target = origin
			});
			if (path.Status != NavMeshPathStatus.Complete || path.Points.Count == 0)
			{
				continue;
			}

			candidate = path.Points[0].Position;
			if ((candidate - origin).WithZ(0f).Length < minimumDistance)
			{
				continue;
			}

			var ground = Scene.Trace.FromTo(
				from: candidate + Vector3.Up * 80f,
				to: candidate - Vector3.Up * 120f
			).IgnoreDynamic().Run();
			if (!ground.Hit || ground.StartedSolid || ground.Normal.z < 0.98f)
			{
				continue;
			}

			candidate = ground.EndPosition;
			var clearance = Scene.Trace.Box(
				bbox: footprint,
				from: candidate,
				to: candidate + Vector3.Up
			).IgnoreDynamic().Run();
			if (clearance.Hit || clearance.StartedSolid || (landing && !HasFlatLandingGround(candidate)))
			{
				continue;
			}

			position = candidate;
			return true;
		}

		return false;
	}

	private bool HasFlatLandingGround(Vector3 center)
	{
		foreach (var angle in new[] { 0f, 90f, 180f, 270f })
		{
			var edge = center + Rotation.FromYaw(angle).Forward * BoardingRadius;
			var ground = Scene.Trace.FromTo(
				from: edge + Vector3.Up * 40f,
				to: edge - Vector3.Up * 40f
			).IgnoreDynamic().Run();
			if (!ground.Hit || ground.StartedSolid || ground.Normal.z < 0.98f
				|| System.MathF.Abs(ground.EndPosition.z - center.z) > 12f)
			{
				return false;
			}
		}

		return true;
	}
}

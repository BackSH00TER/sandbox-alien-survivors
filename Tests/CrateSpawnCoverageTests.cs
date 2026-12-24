using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

internal static class CrateSpawnCoverageTests
{
	public static void MapCoverage()
	{
		var path = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "EnemyPrefabs",
			path3: "game.scene"
		);
		var json = File.ReadAllText(path);
		using var document = JsonDocument.Parse(json);
		var objects = document.RootElement.GetProperty("GameObjects").EnumerateArray()
			.Where(obj => obj.TryGetProperty("Name", out _)).ToArray();
		var boundary = objects.Single(obj => obj.GetProperty("Name").GetString() == "OutOfBoundsCollider");
		var boundaryPosition = ReadVector(boundary, "Position");
		var walls = boundary.GetProperty("Components").EnumerateArray()
			.Select(component =>
			{
				var center = ReadVector(component, "Center");
				var size = ReadVector(component, "Scale");
				return (Center: boundaryPosition + center, Size: size);
			}).ToArray();
		var verticalWalls = walls.Where(wall => wall.Size.x < wall.Size.y).ToArray();
		var horizontalWalls = walls.Where(wall => wall.Size.y < wall.Size.x).ToArray();
		var minX = verticalWalls.Min(wall => wall.Center.x + wall.Size.x * 0.5f);
		var maxX = verticalWalls.Max(wall => wall.Center.x - wall.Size.x * 0.5f);
		var minY = horizontalWalls.Min(wall => wall.Center.y + wall.Size.y * 0.5f);
		var maxY = horizontalWalls.Max(wall => wall.Center.y - wall.Size.y * 0.5f);
		var environment = objects.Single(obj => obj.GetProperty("Name").GetString() == "Environment");
		var floor = environment.GetProperty("Children").EnumerateArray()
			.Single(obj => obj.GetProperty("Name").GetString() == "Plane");
		var floorPosition = ReadVector(floor, "Position");
		var floorScale = ReadVector(floor, "Scale");
		var floorCollider = floor.GetProperty("Components").EnumerateArray()
			.Single(component => component.GetProperty("__type").GetString() == "Sandbox.BoxCollider");
		var floorSize = ReadVector(floorCollider, "Scale");
		var spawnPoints = objects.Single(obj => obj.GetProperty("Name").GetString() == "PlayerSpawnPoints");
		var spawn = spawnPoints.GetProperty("Children")[0];
		var origin = ReadVector(spawn, "Position");
		origin.z = floorPosition.z + floorSize.z * floorScale.z * 0.5f;
		Check(floorSize.x * floorScale.x > maxX - minX,
			"The scene fixture must include floor outside the enclosing walls to reproduce the bounds regression.");

		var coverage = new CrateSpawnCoverage(origin);
		while (!coverage.IsComplete)
		{
			coverage.Advance(budget: 16, resolve: ResolveArena);
		}

		Check(coverage.Positions.Count == 256, "The enclosed new-map-sized arena should expose all 256 connected cells.");
		foreach (var x in new[] { -1, 1 })
		{
			foreach (var y in new[] { -1, 1 })
			{
				var coversCorner = coverage.Positions.Any(point => point.x * x > 1800f && point.y * y > 1800f);
				Check(coversCorner, "Coverage must reach each outer quadrant, not just the original 900-unit circle.");
			}
		}

		var manager = objects.Single(obj => obj.GetProperty("Name").GetString() == "GameManager");
		var spawner = manager.GetProperty("Components").EnumerateArray()
			.Single(component => component.GetProperty("__type").GetString() == "GameCrateSpawner");
		var referenceCount = spawner.GetProperty("MaxCrates").GetInt32();
		var referenceRadius = spawner.GetProperty("SpawnRadius").GetSingle();
		var count = coverage.GetCrateCount(referenceCount: referenceCount, referenceRadius: referenceRadius);
		Check(count == 46, "The larger accessible area should preserve the original crate density.");
		var staysInsideWalls = coverage.Positions.All(point => point.x > minX && point.x < maxX
			&& point.y > minY && point.y < maxY);
		Check(staysInsideWalls,
			"Coverage must not escape the enclosing walls onto the larger floor outside.");

		bool ResolveArena(
			Vector3 from,
			Vector3 candidate,
			out Vector3 ground
		)
		{
			ground = candidate;
			return candidate.x - 21f > minX && candidate.x + 21f < maxX
				&& candidate.y - 21f > minY && candidate.y + 21f < maxY;
		}
	}

	public static void BlockedPassages()
	{
		var coverage = new CrateSpawnCoverage(Vector3.Zero);
		while (!coverage.IsComplete)
		{
			coverage.Advance(budget: 16, resolve: ResolveDividedArena);
		}

		Check(coverage.Positions.Count == 49, "Only the connected side of a divided floor should be sampled.");
		var staysOnConnectedSide = coverage.Positions.All(point => point.x < 750f);
		Check(staysOnConnectedSide, "A wall between clear endpoints must block traversal.");

		var detourCoverage = new CrateSpawnCoverage(Vector3.Zero);
		while (!detourCoverage.IsComplete)
		{
			detourCoverage.Advance(budget: 16, resolve: ResolveDetour);
		}

		Check(detourCoverage.Positions.Count == 25, "A failed connection must not exclude ground reachable around the obstacle from another cell.");

		static bool ResolveDetour(
			Vector3 from,
			Vector3 candidate,
			out Vector3 ground
		)
		{
			ground = candidate;
			var crossesBarrier = (from.x < 150f) != (candidate.x < 150f)
				&& from.y == 0f && candidate.y == 0f;
			var inArena = MathF.Abs(candidate.x) <= 600f && MathF.Abs(candidate.y) <= 600f;
			return inArena && !crossesBarrier;
		}

		static bool ResolveDividedArena(
			Vector3 from,
			Vector3 candidate,
			out Vector3 ground
		)
		{
			ground = candidate;
			var crossesWall = from.x < 750f && candidate.x >= 750f;
			var inArena = MathF.Abs(candidate.x) <= 1200f && MathF.Abs(candidate.y) <= 900f;
			return inArena && !crossesWall;
		}
	}

	public static void GroundHeights()
	{
		var coverage = new CrateSpawnCoverage(Vector3.Zero);
		while (!coverage.IsComplete)
		{
			coverage.Advance(budget: 16, resolve: ResolveSlope);
		}

		Check(coverage.Positions.Count == 25, "Connected changes in floor height must not truncate coverage.");
		var retainsHeights = coverage.Positions.All(point => point.z == point.x * 0.02f);
		Check(retainsHeights, "Resolved ground heights must be retained for later traces.");

		static bool ResolveSlope(
			Vector3 from,
			Vector3 candidate,
			out Vector3 ground
		)
		{
			Check(candidate.z == from.z, "Each probe must start at the connected cell's floor height, not the spawner's height.");
			ground = candidate;
			ground.z = candidate.x * 0.02f;
			return MathF.Abs(candidate.x) <= 600f && MathF.Abs(candidate.y) <= 600f;
		}
	}

	public static void BoundedWorkAndDensity()
	{
		var coverage = new CrateSpawnCoverage(Vector3.Zero);
		var calls = 0;
		coverage.Advance(budget: 1, resolve: ResolveInfiniteFloor);
		Check(calls == 4 && !coverage.IsComplete, "A frame budget must bound ground probes rather than scan the entire map at once.");
		while (!coverage.IsComplete)
		{
			var before = calls;
			coverage.Advance(budget: 16, resolve: ResolveInfiniteFloor);
			Check(calls - before <= 64, "Every update must respect its discovery budget.");
		}

		Check(coverage.Positions.Count == CrateSpawnCoverage.MaximumCells, "Infinite or malformed floors must have a finite discovery cap.");
		var maximumCount = coverage.GetCrateCount(referenceCount: 5, referenceRadius: 900f);
		Check(maximumCount == 50, "Large maps must respect the existing maximum of 50 live crates.");
		var smallCoverage = new CrateSpawnCoverage(Vector3.Zero);
		var minimumCount = smallCoverage.GetCrateCount(referenceCount: 5, referenceRadius: 900f);
		Check(minimumCount == 5, "Small maps must retain the configured base count.");

		bool ResolveInfiniteFloor(
			Vector3 from,
			Vector3 candidate,
			out Vector3 ground
		)
		{
			calls++;
			ground = candidate;
			return true;
		}
	}

	public static void DistributedCells()
	{
		var coverage = new CrateSpawnCoverage(Vector3.Zero);
		while (!coverage.IsComplete)
		{
			coverage.Advance(budget: 16, resolve: ResolveArena);
		}

		var random = new Random(133);
		for (var pass = 0; pass < 2; pass++)
		{
			var drawn = new HashSet<Vector3>();
			for (var i = 0; i < coverage.Positions.Count; i++)
			{
				var index = random.Next(coverage.RemainingCellCount);
				var position = coverage.TakeCell(index);
				Check(drawn.Add(position), "A placement pass must visit every cell before repeating any cell.");
			}

			Check(drawn.SetEquals(coverage.Positions), "Initial and replacement placement passes must cover the entire map.");
		}

		static bool ResolveArena(
			Vector3 from,
			Vector3 candidate,
			out Vector3 ground
		)
		{
			ground = candidate;
			return MathF.Abs(candidate.x) <= 2100f && MathF.Abs(candidate.y) <= 2100f;
		}
	}

	public static void SupportedConnections()
	{
		var end = new Vector3(
			x: 300f,
			y: 0f,
			z: 0f
		);
		var crossedGap = CrateSpawnCoverage.TryFollowGround(
			from: Vector3.Zero,
			candidate: end,
			resolve: ResolveGap,
			ground: out _
		);
		Check(!crossedGap, "Clear endpoints must not allow discovery or jittered placement to jump across unsupported ground.");

		var followedSlope = CrateSpawnCoverage.TryFollowGround(
			from: Vector3.Zero,
			candidate: end,
			resolve: ResolveSlope,
			ground: out var ground
		);
		Check(followedSlope && ground.z == 90f, "Short connected probes must retain resolved heights beyond one probe's vertical range.");

		static bool ResolveGap(
			Vector3 from,
			Vector3 candidate,
			out Vector3 ground
		)
		{
			Check((candidate - from).Length <= 40.01f, "Each connection must probe support at crate-width intervals.");
			ground = candidate;
			return candidate.x < 100f || candidate.x > 200f;
		}

		static bool ResolveSlope(
			Vector3 from,
			Vector3 candidate,
			out Vector3 ground
		)
		{
			Check(candidate.z == from.z, "Each short ground probe must use the previous resolved height.");
			ground = candidate;
			ground.z = candidate.x * 0.3f;
			return ground.z - from.z <= 18f;
		}
	}

	private static Vector3 ReadVector(JsonElement parent, string propertyName)
	{
		var value = parent.GetProperty(propertyName);
		var text = value.GetString();
		var parts = text.Split(',');
		var x = float.Parse(parts[0], CultureInfo.InvariantCulture);
		var y = float.Parse(parts[1], CultureInfo.InvariantCulture);
		var z = float.Parse(parts[2], CultureInfo.InvariantCulture);
		return new Vector3(
			x: x,
			y: y,
			z: z
		);
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

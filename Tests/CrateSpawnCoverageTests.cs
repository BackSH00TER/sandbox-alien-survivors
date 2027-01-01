using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

internal static class CrateSpawnCoverageTests
{
	public static void Descent()
	{
		var previous = 300f;
		for (var frame = 0; frame <= 240; frame++)
		{
			var age = frame / 60f;
			var height = CrateDeliveryMotion.HeightAt(
				height: 300f,
				speed: 90f,
				age: age
			);
			Check(height >= 0f && height <= previous, "Crates must descend without bouncing or crossing their landing plane.");
			previous = height;
		}
		Check(previous == 0f, "A normal delivery must reach the ground, not hover indefinitely.");
	}

	public static void ShortDelivery()
	{
		var airborne = CrateDeliveryMotion.HeightAt(
			height: 45f,
			speed: 90f,
			age: 0.25f
		);
		Check(airborne == 22.5f, "A shortened delivery must use its actual roof clearance, not the normal flight height.");
		var landed = CrateDeliveryMotion.HeightAt(
			height: 45f,
			speed: 90f,
			age: 0.5f
		);
		Check(landed == 0f, "Landing occurs at the exact shortened-delivery deadline.");
		var futureClock = CrateDeliveryMotion.HeightAt(
			height: 45f,
			speed: 90f,
			age: -0.1f
		);
		Check(futureClock == 45f, "A negative peer clock offset cannot raise a crate through its approved ceiling.");
		var lateJoin = CrateDeliveryMotion.HeightAt(
			height: 45f,
			speed: 90f,
			age: 100f
		);
		Check(lateJoin == 0f, "An old delivery must remain grounded on late join.");
	}

	public static void InvalidDelivery()
	{
		foreach (var speed in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
		{
			var rejected = false;
			try
			{
				CrateDeliveryMotion.HeightAt(
					height: 300f,
					speed: speed,
					age: 1f
				);
			}
			catch (ArgumentOutOfRangeException)
			{
				rejected = true;
			}
			Check(rejected, "Invalid delivery speed must be rejected rather than causing a permanent airborne crate.");
		}
	}

	public static void MapCoverage()
	{
		var path = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "EnemyPrefabs",
			path3: "game.scene"
		);
		var json = File.ReadAllText(path);
		using var document = JsonDocument.Parse(json);
		var navigation = document.RootElement.GetProperty("SceneProperties").GetProperty("NavMesh");
		var navigationEnabled = navigation.GetProperty("Enabled").GetBoolean();
		Check(navigationEnabled, "The gameplay scene must enable shared navigation for crate and airdrop placement.");
		var bakeReference = navigation.GetProperty("BakedDataPath").GetProperty("path").GetString();
		var relativeBakePath = bakeReference["scenes/".Length..].Replace('/', Path.DirectorySeparatorChar);
		var bakePath = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "EnemyPrefabs",
			path3: relativeBakePath
		);
		var bake = File.ReadAllBytes(bakePath);
		Check(bake.Length > 0, "The scene's shared navigation bake must be included, not just its reference.");
		var objects = document.RootElement.GetProperty("GameObjects").EnumerateArray()
			.Where(obj => obj.TryGetProperty("Name", out _)).ToArray();
		var navigationBlockers = objects.Single(obj => obj.GetProperty("Name").GetString() == "House Navigation Blockers");
		var hasBlockedAreas = navigationBlockers.GetProperty("Components").EnumerateArray()
			.Any(component => component.GetProperty("__type").GetString() == "Sandbox.NavMeshArea"
				&& component.GetProperty("IsBlocker").GetBoolean());
		Check(hasBlockedAreas, "Shared navigation must retain the house/backyard blockers used for crate reachability.");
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
		var halfSize = floorSize * floorScale * 0.5f;
		var bounds = new BBox(floorPosition - halfSize, floorPosition + halfSize);
		Check(bounds.Size.x > maxX - minX,
			"The scene fixture must include floor outside the enclosing walls to reproduce the bounds regression.");

		var coverage = new CrateSpawnCoverage(bounds);
		while (!coverage.IsComplete)
		{
			coverage.Advance(budget: 16, resolve: ResolveArena);
		}

		Check(coverage.Positions.Count == 256, "The scene-sized unobstructed envelope should accept 256 connected sample cells.");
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
		Check(count == 46, "The larger accepted area should preserve the original crate density.");
		var staysInsideWalls = coverage.Positions.All(point => point.x > minX && point.x < maxX
			&& point.y > minY && point.y < maxY);
		Check(staysInsideWalls, "Disconnected floor outside the walls must not contribute.");

		bool ResolveArena(BBox cell, out Vector3 ground)
		{
			ground = cell.Center;
			ground.z = bounds.Maxs.z;
			return ground.x - 21f > minX && ground.x + 21f < maxX
				&& ground.y - 21f > minY && ground.y + 21f < maxY;
		}
	}

	public static void BlockedPassages()
	{
		var bounds = CreateBounds(1200f);
		var coverage = new CrateSpawnCoverage(bounds);
		while (!coverage.IsComplete)
		{
			coverage.Advance(budget: 16, resolve: ResolveReachable);
		}

		Check(coverage.Positions.Count == 8, "Only cells whose navigation resolver finds a complete route may contribute.");
		var rejectsDisconnectedSide = coverage.Positions.All(point => point.x < 0f);
		Check(rejectsDisconnectedSide, "A disconnected navmesh island must not contribute.");
		var includesDetour = coverage.Positions.Any(point => point.x == -450f && point.y == 450f);
		Check(includesDetour, "A cell reachable by a winding path must not depend on neighboring grid connections.");

		static bool ResolveReachable(BBox cell, out Vector3 ground)
		{
			ground = cell.Center;
			return ground.x < 0f;
		}
	}

	public static void GroundHeights()
	{
		var bounds = CreateBounds(600f);
		var coverage = new CrateSpawnCoverage(bounds);
		while (!coverage.IsComplete)
		{
			coverage.Advance(budget: 16, resolve: ResolveSlope);
		}

		Check(coverage.Positions.Count == 4, "All reachable cells should be retained regardless of floor elevation.");
		var retainsHeights = coverage.Positions.All(point => point.z == point.x * 0.3f);
		Check(retainsHeights, "Navigation-resolved ground heights must be retained.");

		static bool ResolveSlope(BBox cell, out Vector3 ground)
		{
			ground = cell.Center;
			ground.z = ground.x * 0.3f;
			return true;
		}
	}

	public static void BoundedWorkAndDensity()
	{
		var bounds = CreateBounds(60000f);
		var coverage = new CrateSpawnCoverage(bounds);
		var calls = 0;
		coverage.Advance(budget: 1, resolve: ResolveGround);
		Check(calls == 1 && !coverage.IsComplete, "A frame budget must bound navigation sampling calls.");
		while (!coverage.IsComplete)
		{
			var before = calls;
			coverage.Advance(budget: 16, resolve: ResolveGround);
			Check(calls - before <= 16, "Every update must respect its cell budget.");
		}

		Check(coverage.Positions.Count == 1024, "Large bounds must use at most 32 by 32 sample cells.");
		var reachesAllBounds = coverage.Positions.Min(point => point.x) < -28000f
			&& coverage.Positions.Max(point => point.x) > 28000f
			&& coverage.Positions.Min(point => point.y) < -28000f
			&& coverage.Positions.Max(point => point.y) > 28000f;
		Check(reachesAllBounds, "The sampling cap must coarsen cells, never truncate coverage to central bounds.");
		var maximumCount = coverage.GetCrateCount(referenceCount: 5, referenceRadius: 900f);
		Check(maximumCount == 50, "Large maps must respect the existing maximum of 50 live crates.");
		var smallBounds = CreateBounds(100f);
		var smallCoverage = new CrateSpawnCoverage(smallBounds);
		smallCoverage.Advance(budget: 16, resolve: ResolveGround);
		var minimumCount = smallCoverage.GetCrateCount(referenceCount: 5, referenceRadius: 900f);
		Check(minimumCount == 5, "Small maps must retain the configured base count.");
		var emptyCoverage = new CrateSpawnCoverage(smallBounds);
		emptyCoverage.Advance(budget: 16, resolve: RejectGround);
		Check(emptyCoverage.IsComplete && emptyCoverage.RemainingCellCount == 0,
			"Missing or disconnected navigation must complete with no accepted cells so the spawner can log and retry.");

		bool ResolveGround(BBox cell, out Vector3 ground)
		{
			calls++;
			ground = cell.Center;
			return true;
		}

		static bool RejectGround(BBox cell, out Vector3 ground)
		{
			ground = default;
			return false;
		}
	}

	public static void DistributedCells()
	{
		var bounds = CreateBounds(4200f);
		var coverage = new CrateSpawnCoverage(bounds);
		while (!coverage.IsComplete)
		{
			coverage.Advance(budget: 16, resolve: ResolveGround);
		}

		var random = new Random(133);
		for (var pass = 0; pass < 2; pass++)
		{
			var drawn = new HashSet<Vector3>();
			for (var i = 0; i < coverage.Positions.Count; i++)
			{
				var index = random.Next(coverage.RemainingCellCount);
				var cell = coverage.TakeCell(index);
				var added = drawn.Add(cell.Center);
				Check(added, "A placement pass must visit every accepted cell before repeating any cell.");
			}

			var coversAcceptedCells = drawn.SetEquals(coverage.Positions);
			Check(coversAcceptedCells, "Initial and replacement placement passes must cover the entire accepted map.");
		}

		static bool ResolveGround(BBox cell, out Vector3 ground)
		{
			ground = cell.Center;
			return true;
		}
	}

	public static void NavigationContract()
	{
		var path = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "CrateSpawning",
			path3: "GameCrateSpawner.cs"
		);
		var source = File.ReadAllText(path);
		var usesNavigationBounds = source.Contains("var bounds = Scene.NavMesh.Bounds;");
		Check(usesNavigationBounds, "Sampling must use the navigation mesh's real bounds.");
		var samplesNavigation = source.Contains("Scene.NavMesh.GetRandomPoint(bounds)");
		Check(samplesNavigation, "Crate and airdrop placement must sample the shared navigation mesh.");
		var requiresCompletePath = source.Contains("Start = _coverageOrigin") && source.Contains("Target = point.Value")
			&& source.Contains("path.Status != NavMeshPathStatus.Complete");
		Check(requiresCompletePath,
			"Partial/failed paths from the player spawn must be rejected, not treated as reachable ground.");
		var warnsOnMissingNavigation = source.Contains("!Scene.NavMesh.IsEnabled")
			&& source.Contains("Log.Warning(\"CrateSpawner requires an enabled navigation mesh;");
		Check(warnsOnMissingNavigation,
			"Missing navigation must produce an explicit warning, not silently revert to unsafe radius placement.");
		var waitsForNavigation = source.Contains("Scene.NavMesh.IsGenerating || Scene.NavMesh.IsDirty");
		Check(waitsForNavigation, "Coverage must wait for regeneration instead of sampling incomplete navigation.");
		var checksClearance = source.Contains("var bounds = ClearanceBounds;")
			&& source.Contains("clearance.Hit || clearance.StartedSolid");
		Check(checksClearance, "Navigation reachability does not replace actual crate clearance checks.");
	}

	private static BBox CreateBounds(float size)
	{
		var minimum = new Vector3(
			x: -size * 0.5f,
			y: -size * 0.5f,
			z: -100f
		);
		var maximum = new Vector3(
			x: size * 0.5f,
			y: size * 0.5f,
			z: 100f
		);
		return new BBox(minimum, maximum);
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

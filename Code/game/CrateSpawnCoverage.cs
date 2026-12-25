using System;
using System.Collections.Generic;

/// <summary>Incrementally discovers connected ground without requiring a baked navigation mesh.</summary>
internal sealed class CrateSpawnCoverage
{
	internal const float CellSize = 300f;
	internal const int MaximumCells = 1024;
	internal const int MaximumCrates = 50;

	internal delegate bool GroundResolver(
		Vector3 from,
		Vector3 candidate,
		out Vector3 ground
	);

	private readonly Vector3 _origin;
	private readonly Queue<(int X, int Y, Vector3 Ground)> _pending = new();
	private readonly HashSet<(int X, int Y)> _visited = new();
	private readonly List<int> _remainingCells = new();
	internal List<Vector3> Positions { get; } = new();
	internal bool IsComplete => _pending.Count == 0;
	internal int RemainingCellCount => _remainingCells.Count == 0 ? Positions.Count : _remainingCells.Count;

	internal CrateSpawnCoverage(Vector3 origin)
	{
		_origin = origin;
		Positions.Add(origin);
		_pending.Enqueue((0, 0, origin));
		_visited.Add((0, 0));
	}

	internal void Advance(int budget, GroundResolver resolve)
	{
		for (var i = 0; i < budget && _pending.Count > 0; i++)
		{
			var cell = _pending.Dequeue();
			Visit(
				x: cell.X + 1,
				y: cell.Y,
				from: cell.Ground,
				resolve: resolve
			);
			Visit(
				x: cell.X - 1,
				y: cell.Y,
				from: cell.Ground,
				resolve: resolve
			);
			Visit(
				x: cell.X,
				y: cell.Y + 1,
				from: cell.Ground,
				resolve: resolve
			);
			Visit(
				x: cell.X,
				y: cell.Y - 1,
				from: cell.Ground,
				resolve: resolve
			);
		}
	}

	internal Vector3 TakeCell(int index)
	{
		if (_remainingCells.Count == 0)
		{
			for (var i = 0; i < Positions.Count; i++)
			{
				_remainingCells.Add(i);
			}
		}

		var position = Positions[_remainingCells[index]];
		_remainingCells.RemoveAt(index);
		return position;
	}

	internal static bool TryFollowGround(
		Vector3 from,
		Vector3 candidate,
		GroundResolver resolve,
		out Vector3 ground
	)
	{
		var distance = (candidate - from).Length;
		var requiredSteps = (int)MathF.Ceiling(distance / 40f);
		var steps = Math.Max(1, requiredSteps);
		ground = from;
		for (var step = 1; step <= steps; step++)
		{
			var next = from + (candidate - from) * (step / (float)steps);
			next.z = ground.z;
			if (!resolve(
				from: ground,
				candidate: next,
				ground: out var resolved
			))
			{
				ground = default;
				return false;
			}

			ground = resolved;
		}

		return true;
	}

	private void Visit(
		int x,
		int y,
		Vector3 from,
		GroundResolver resolve
	)
	{
		if (Positions.Count >= MaximumCells || _visited.Contains((x, y)))
		{
			return;
		}

		var candidate = new Vector3(
			x: _origin.x + x * CellSize,
			y: _origin.y + y * CellSize,
			z: from.z
		);
		if (!resolve(
			from: from,
			candidate: candidate,
			ground: out var ground
		))
		{
			return;
		}

		_visited.Add((x, y));
		Positions.Add(ground);
		_pending.Enqueue((x, y, ground));
	}

	internal int GetCrateCount(int referenceCount, float referenceRadius)
	{
		var accessibleArea = Positions.Count * CellSize * CellSize;
		var referenceArea = MathF.PI * referenceRadius * referenceRadius;
		var scaledCount = (int)MathF.Ceiling(referenceCount * accessibleArea / referenceArea);
		return Math.Clamp(
			value: scaledCount,
			min: referenceCount,
			max: MaximumCrates
		);
	}
}

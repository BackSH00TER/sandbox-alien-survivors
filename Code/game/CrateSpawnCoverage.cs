using System;
using System.Collections.Generic;

/// <summary>Stratifies navigation bounds for mapwide sampling and reference-density scaling.</summary>
internal sealed class CrateSpawnCoverage
{
	internal const float CellSize = 300f;
	internal const int MaximumCellsPerAxis = 32;
	internal const int MaximumCrates = 50;

	internal delegate bool CellResolver(BBox bounds, out Vector3 position);

	private readonly BBox _bounds;
	private readonly int _columns;
	private readonly int _rows;
	private readonly float _width;
	private readonly float _height;
	private readonly List<BBox> _cells = new();
	private readonly List<int> _remainingCells = new();
	private int _nextCell;

	internal List<Vector3> Positions { get; } = new();
	internal bool IsComplete => _nextCell == _columns * _rows;
	internal int RemainingCellCount => _remainingCells.Count == 0 ? _cells.Count : _remainingCells.Count;

	internal CrateSpawnCoverage(BBox bounds)
	{
		_bounds = bounds;
		var columns = (int)MathF.Ceiling(bounds.Size.x / CellSize);
		var rows = (int)MathF.Ceiling(bounds.Size.y / CellSize);
		_columns = Math.Clamp(
			value: columns,
			min: 1,
			max: MaximumCellsPerAxis
		);
		_rows = Math.Clamp(
			value: rows,
			min: 1,
			max: MaximumCellsPerAxis
		);
		_width = bounds.Size.x / _columns;
		_height = bounds.Size.y / _rows;
	}

	internal void Advance(int budget, CellResolver resolve)
	{
		for (var i = 0; i < budget && !IsComplete; i++)
		{
			var column = _nextCell % _columns;
			var row = _nextCell / _columns;
			_nextCell++;
			var minimum = new Vector3(
				x: _bounds.Mins.x + column * _width,
				y: _bounds.Mins.y + row * _height,
				z: _bounds.Mins.z
			);
			var maximum = new Vector3(
				x: _bounds.Mins.x + (column + 1) * _width,
				y: _bounds.Mins.y + (row + 1) * _height,
				z: _bounds.Maxs.z
			);
			var cell = new BBox(minimum, maximum);
			if (resolve(cell, out var position))
			{
				_cells.Add(cell);
				Positions.Add(position);
			}
		}
	}

	internal BBox TakeCell(int index)
	{
		if (_remainingCells.Count == 0)
		{
			for (var i = 0; i < _cells.Count; i++)
			{
				_remainingCells.Add(i);
			}
		}

		var cell = _cells[_remainingCells[index]];
		_remainingCells.RemoveAt(index);
		return cell;
	}

	internal int GetCrateCount(int referenceCount, float referenceRadius)
	{
		var accessibleArea = _cells.Count * _width * _height;
		var referenceArea = MathF.PI * referenceRadius * referenceRadius;
		var scaledCount = (int)MathF.Ceiling(referenceCount * accessibleArea / referenceArea);
		return Math.Clamp(
			value: scaledCount,
			min: referenceCount,
			max: MaximumCrates
		);
	}
}

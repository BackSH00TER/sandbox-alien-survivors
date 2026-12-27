using System;
using System.Collections.Generic;
using System.Linq;

public readonly record struct GameStatBucket(
	int Index,
	string Key,
	float Amount
);

public readonly record struct GameStatMoment(
	float Seconds,
	string Kind,
	string Label,
	string Icon = ""
);

public readonly record struct GameStatPoint(float Seconds, float Value);

/// <summary>A departed player's stats, kept so they can continue after rejoining the round.</summary>
public sealed class GameStatRecord
{
	public Dictionary<string, float> Totals { get; init; } = new();
	public List<GameStatBucket> Buckets { get; init; } = new();
	public List<GameStatMoment> Moments { get; init; } = new();
	public List<GameStatPoint> Levels { get; init; } = new();
	public float Duration { get; init; }
	public bool IsRoundOver { get; init; }
}

/// <summary>Sparse bucket deltas kept by the host. Combat events are never retained individually.</summary>
public sealed class GameStatHistory
{
	public const int BucketSeconds = 15;
	// Ignores rounding differences between summed buckets and the running total.
	private const float RestoreTolerance = 0.01f;
	private readonly Dictionary<(int Index, string Key), float> _buckets = new();

	public int Count => _buckets.Count;

	public void Add(
		string key,
		float amount,
		float seconds
	)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(key);
		if (!float.IsFinite(amount) || amount <= 0f)
		{
			throw new ArgumentOutOfRangeException(nameof(amount));
		}

		ValidateSeconds(seconds);
		var index = (int)MathF.Floor(seconds / BucketSeconds);
		var bucketKey = (index, key);
		_buckets.TryGetValue(bucketKey, out var previous);
		_buckets[bucketKey] = previous + amount;
	}

	/// <summary>
	/// Continue a previous host's history. Amounts it counted in the totals but had not published yet are added at
	/// the current time, so the graph still ends on the same totals.
	/// </summary>
	public void Restore(
		IEnumerable<GameStatBucket> buckets,
		IEnumerable<KeyValuePair<string, float>> totals,
		float seconds
	)
	{
		var restored = new Dictionary<string, float>();
		foreach (var bucket in buckets)
		{
			_buckets[(bucket.Index, bucket.Key)] = bucket.Amount;
			restored[bucket.Key] = restored.GetValueOrDefault(bucket.Key) + bucket.Amount;
		}

		foreach (var total in totals)
		{
			var missing = total.Value - restored.GetValueOrDefault(total.Key);
			if (missing > RestoreTolerance)
			{
				Add(
					key: total.Key,
					amount: missing,
					seconds: seconds
				);
			}
		}
	}

	public List<GameStatBucket> Snapshot()
	{
		return _buckets
			.OrderBy(pair => pair.Key.Index)
			.ThenBy(pair => pair.Key.Key)
			.Select(pair => new GameStatBucket(
				Index: pair.Key.Index,
				Key: pair.Key.Key,
				Amount: pair.Value
			))
			.ToList();
	}

	/// <summary>Carry totals through quiet buckets and include the final partial bucket.</summary>
	public static List<GameStatPoint> BuildSeries(
		IEnumerable<GameStatBucket> buckets,
		string key,
		float duration
	)
	{
		ValidateSeconds(duration);
		var deltas = buckets.Where(bucket => bucket.Key == key)
			.GroupBy(bucket => bucket.Index)
			.ToDictionary(group => group.Key, group => group.Sum(bucket => bucket.Amount));
		var points = new List<GameStatPoint> { new(0f, 0f) };
		var lastIndex = (int)MathF.Floor(duration / BucketSeconds);
		var total = 0f;
		for (var index = 0; index <= lastIndex; index++)
		{
			total += deltas.GetValueOrDefault(index);
			var seconds = MathF.Min((index + 1f) * BucketSeconds, duration);
			var point = new GameStatPoint(seconds, total);
			if (points[^1].Seconds == seconds)
			{
				points[^1] = point;
			}
			else
			{
				points.Add(point);
			}
		}

		return points;
	}

	/// <summary>Horizontal steps preserve level-up times rather than interpolating progression.</summary>
	public static List<GameStatPoint> BuildLevelSeries(IEnumerable<GameStatPoint> levels, float duration)
	{
		ValidateSeconds(duration);
		var points = new List<GameStatPoint> { new(0f, 1f) };
		var previous = points[0];
		foreach (var level in levels)
		{
			ValidateSeconds(level.Seconds);
			if (!float.IsFinite(level.Value) || level.Value < previous.Value || level.Seconds < previous.Seconds || level.Seconds > duration)
			{
				throw new ArgumentException("Level history must be chronological, nondecreasing, and within the round.", nameof(levels));
			}

			if (level.Value != previous.Value)
			{
				points.Add(new GameStatPoint(level.Seconds, previous.Value));
				points.Add(level);
			}

			previous = level;
		}

		if (points[^1].Seconds < duration)
		{
			points.Add(new GameStatPoint(duration, previous.Value));
		}

		return points;
	}

	private static void ValidateSeconds(float seconds)
	{
		if (!float.IsFinite(seconds) || seconds < 0f || seconds / BucketSeconds >= int.MaxValue)
		{
			throw new ArgumentOutOfRangeException(nameof(seconds));
		}
	}
}

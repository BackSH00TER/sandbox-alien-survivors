using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>One marker on a timeline lane, holding every moment that would have been drawn on top of it.</summary>
public sealed class TimelineCluster
{
	public float Position { get; init; }
	public List<GameStatMoment> Moments { get; } = new();

	/// <summary>A death or revive is never hidden behind an upgrade icon.</summary>
	public GameStatMoment Lead
	{
		get
		{
			var survival = Moments.Where(moment => moment.Kind == "survival").ToList();
			return survival.Count > 0 ? survival[0] : Moments[0];
		}
	}

	/// <summary>How many moments the marker stands for. A revive belongs to the death before it, so it is not counted.</summary>
	public int Count
	{
		get
		{
			var count = Moments.Count(moment => !IsRevive(moment));
			return Math.Max(1, count);
		}
	}

	/// <summary>Deaths are recorded with an icon and revives without one.</summary>
	public static bool IsRevive(GameStatMoment moment)
	{
		return moment.Kind == "survival" && string.IsNullOrEmpty(moment.Icon);
	}

	/// <summary>
	/// Place moments along a lane. Markers are always at least <paramref name="spacing"/> apart and stay inside the
	/// lane, so none can overlap: a moment too close to the previous marker joins it instead.
	/// </summary>
	public static List<TimelineCluster> Build(
		IEnumerable<GameStatMoment> moments,
		float duration,
		float width,
		float spacing
	)
	{
		if (duration <= 0f || spacing <= 0f || width < spacing)
		{
			throw new ArgumentOutOfRangeException(nameof(width), "A lane needs a duration and room for one marker.");
		}

		var clusters = new List<TimelineCluster>();
		foreach (var moment in moments.OrderBy(moment => moment.Seconds))
		{
			var position = Math.Clamp(
				value: moment.Seconds / duration * width,
				min: spacing / 2f,
				max: width - spacing / 2f
			);
			if (clusters.Count == 0 || position - clusters[^1].Position >= spacing)
			{
				clusters.Add(new TimelineCluster { Position = position });
			}

			clusters[^1].Moments.Add(moment);
		}

		return clusters;
	}
}

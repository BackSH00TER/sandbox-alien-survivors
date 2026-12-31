using System;
using System.Collections.Generic;
using System.Linq;

public static class TimelineClusterTests
{
	public static void Spacing()
	{
		var random = new Random(7);
		var moments = Enumerable.Range(0, 200)
			.Select(_ => Upgrade(seconds: random.NextSingle() * 600f))
			.Append(Upgrade(seconds: 0f))
			.Append(Upgrade(seconds: 600f))
			.ToList();
		var clusters = TimelineCluster.Build(
			moments: moments,
			duration: 600f,
			width: 760f,
			spacing: 36f
		);
		for (var i = 0; i < clusters.Count; i++)
		{
			Check(clusters[i].Position >= 18f && clusters[i].Position <= 742f, "Markers must stay inside the lane.");
			Check(i == 0 || clusters[i].Position - clusters[i - 1].Position >= 36f, "Markers must not overlap.");
		}

		Check(clusters.Sum(cluster => cluster.Moments.Count) == moments.Count, "Every moment must be on a marker.");
	}

	public static void Deaths()
	{
		var moments = new List<GameStatMoment>
		{
			Upgrade(seconds: 100f),
			new(101f, "survival", "Deaths", "/ui/icons/skull.svg"),
			new(103f, "survival", "Times revived")
		};
		var clusters = TimelineCluster.Build(
			moments: moments,
			duration: 600f,
			width: 760f,
			spacing: 36f
		);
		Check(clusters.Count == 1, "Moments this close must share a marker.");
		Check(clusters[0].Lead.Label == "Deaths", "The death must lead the marker.");
		Check(clusters[0].Count == 2, "The revive must not be counted.");
	}

	private static GameStatMoment Upgrade(float seconds)
	{
		return new GameStatMoment(
			Seconds: seconds,
			Kind: "modifier",
			Label: "Vacuum",
			Icon: "air"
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

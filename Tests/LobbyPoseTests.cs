using System;
using System.Collections.Generic;

internal static class LobbyPoseTests
{
	private const int LobbySlots = 5;

	public static void UniquePerSlot()
	{
		var names = new HashSet<string>();
		for (var slot = 0; slot < LobbySlots; slot++)
		{
			var pose = LobbyPose.ForSlot(slot);
			Check(names.Add(pose.Name), $"Slot {slot} repeats the pose '{pose.Name}'.");
			Check(pose.RightArm != null || pose.LeftArm != null, $"'{pose.Name}' must pose at least one arm.");
		}

		Check(LobbyPose.ForSlot(LobbyPose.Count) == LobbyPose.ForSlot(0), "Extra slots must reuse poses.");
	}

	public static void UpperArmsStayOutsideBody()
	{
		for (var slot = 0; slot < LobbyPose.Count; slot++)
		{
			var pose = LobbyPose.ForSlot(slot);
			foreach (var arm in new[] { pose.RightArm, pose.LeftArm })
			{
				if (arm == null)
				{
					continue;
				}

				Check(arm.Upper.Normal.y > 0.5f, $"'{pose.Name}' must raise its upper arm away from the body.");
				Check(arm.Lower.Length > 0.1f, $"'{pose.Name}' needs a forearm direction.");
			}
		}
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

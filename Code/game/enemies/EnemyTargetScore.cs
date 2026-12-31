/// <summary>Ranks players for enemies that nobody has provoked. The lowest score is chased.</summary>
internal static class EnemyTargetScore
{
	/// <summary>Extra distance an enemy will travel to avoid each enemy already chasing a closer player.</summary>
	private const float DistancePerPursuer = 40f;

	public static float Calculate(float distance, int otherPursuers)
	{
		return distance + otherPursuers * DistancePerPursuer;
	}
}

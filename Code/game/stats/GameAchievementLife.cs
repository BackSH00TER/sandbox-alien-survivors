using System;

/// <summary>One connected life, sampled from the host's round clock and existing death total.</summary>
public readonly record struct GameAchievementLife(
	Guid ConnectionId,
	float StartedAt,
	float Deaths,
	bool WasAlive,
	bool Qualified
)
{
	public GameAchievementLife Advance(
		float seconds,
		float deaths,
		bool alive,
		Guid connectionId
	)
	{
		if (!float.IsFinite(seconds) || seconds < 0f || seconds < StartedAt
			|| !float.IsFinite(deaths) || deaths < 0f || connectionId == Guid.Empty)
		{
			throw new ArgumentOutOfRangeException(nameof(seconds), "Achievement life samples require a valid connection, monotonic round time and finite nonnegative death totals.");
		}

		var continuingLife = alive == WasAlive && connectionId == ConnectionId && deaths == Deaths;
		var startedAt = continuingLife ? StartedAt : seconds;
		return new GameAchievementLife(
			ConnectionId: connectionId,
			StartedAt: startedAt,
			Deaths: deaths,
			WasAlive: alive,
			Qualified: Qualified || (alive && continuingLife && seconds - startedAt >= 300f)
		);
	}
}

using System;
using System.Collections.Generic;
using Sandbox;

/// <summary>Menu navigation math for controllers: which button a direction leads to, and how held directions repeat.</summary>
internal static class ControllerNavigation
{
	private const float StickThreshold = 0.5f;
	// Neighbouring buttons can overlap by a rounding error.
	private const float EdgeTolerance = 2f;

	/// <summary>Turns a stick or D-pad position into one of four screen directions, or zero when it is near the middle.</summary>
	public static Vector2 ToDirection(Vector2 input)
	{
		var horizontal = MathF.Abs(input.x);
		var vertical = MathF.Abs(input.y);
		if (MathF.Max(horizontal, vertical) < StickThreshold)
		{
			return Vector2.Zero;
		}

		return horizontal > vertical
			? new Vector2(MathF.Sign(input.x), 0f)
			: new Vector2(0f, MathF.Sign(input.y));
	}

	/// <summary>
	/// Finds the button a direction leads to, or -1 when there is none. The nearest row (or column) wins first,
	/// then the button in it that lines up best. Moving sideways never leaves the current row.
	/// </summary>
	public static int FindNext(
		IReadOnlyList<Rect> rects,
		Rect current,
		Vector2 direction
	)
	{
		var isHorizontal = direction.x != 0f;
		var isForward = direction.x + direction.y > 0f;
		var from = ToSpan(
			rect: current,
			isHorizontal: isHorizontal,
			isForward: isForward
		);
		var nearest = -1;
		var nearestSpan = default(Span);
		for (var i = 0; i < rects.Count; i++)
		{
			var span = ToSpan(
				rect: rects[i],
				isHorizontal: isHorizontal,
				isForward: isForward
			);
			var isAhead = IsAhead(
				from: from,
				span: span,
				isHorizontal: isHorizontal
			);
			if (isAhead && (nearest < 0 || span.Start < nearestSpan.Start))
			{
				nearest = i;
				nearestSpan = span;
			}
		}

		if (nearest < 0)
		{
			return -1;
		}

		var best = nearest;
		var bestOffset = MathF.Abs(nearestSpan.Side - from.Side);
		var rowMiddle = (nearestSpan.Start + nearestSpan.End) * 0.5f;
		for (var i = 0; i < rects.Count; i++)
		{
			var span = ToSpan(
				rect: rects[i],
				isHorizontal: isHorizontal,
				isForward: isForward
			);
			var offset = MathF.Abs(span.Side - from.Side);
			var isAhead = IsAhead(
				from: from,
				span: span,
				isHorizontal: isHorizontal
			);
			if (isAhead && span.Start <= rowMiddle && offset < bestOffset)
			{
				best = i;
				bestOffset = offset;
			}
		}

		return best;
	}

	/// <summary>Steps through a list, wrapping around. An index of -1 enters the list from the matching end.</summary>
	public static int Cycle(
		int index,
		int count,
		int step
	)
	{
		if (index < 0)
		{
			return step > 0 ? 0 : count - 1;
		}

		return (index + step + count) % count;
	}

	/// <summary>Finds the button closest to a point, or -1 when there are none.</summary>
	public static int FindNearest(IReadOnlyList<Rect> rects, Vector2 point)
	{
		var best = -1;
		var bestDistance = float.MaxValue;
		for (var i = 0; i < rects.Count; i++)
		{
			var distance = (rects[i].Center - point).Length;
			if (distance < bestDistance)
			{
				best = i;
				bestDistance = distance;
			}
		}

		return best;
	}

	private static bool IsAhead(
		Span from,
		Span span,
		bool isHorizontal
	)
	{
		if (span.Start < from.End - EdgeTolerance)
		{
			return false;
		}

		return !isHorizontal || (span.SideStart < from.SideEnd && span.SideEnd > from.SideStart);
	}

	// Describes a rect along the direction of travel, so all four directions share the same comparisons.
	private static Span ToSpan(
		Rect rect,
		bool isHorizontal,
		bool isForward
	)
	{
		var low = isHorizontal ? rect.Left : rect.Top;
		var high = isHorizontal ? rect.Right : rect.Bottom;
		return new Span(
			Start: isForward ? low : -high,
			End: isForward ? high : -low,
			SideStart: isHorizontal ? rect.Top : rect.Left,
			SideEnd: isHorizontal ? rect.Bottom : rect.Right
		);
	}

	private readonly record struct Span(
		float Start,
		float End,
		float SideStart,
		float SideEnd
	)
	{
		public float Side => (SideStart + SideEnd) * 0.5f;
	}
}

/// <summary>Turns a held direction into one step, then repeated steps after a short delay.</summary>
internal sealed class ControllerRepeat
{
	private const float FirstDelay = 0.4f;
	private const float RepeatDelay = 0.12f;
	private Vector2 _heldDirection;
	private float _nextStepTime;

	public Vector2 Step(Vector2 direction, float now)
	{
		if (direction != _heldDirection)
		{
			_heldDirection = direction;
			_nextStepTime = now + FirstDelay;
			return direction;
		}

		if (direction == Vector2.Zero || now < _nextStepTime)
		{
			return Vector2.Zero;
		}

		_nextStepTime = now + RepeatDelay;
		return direction;
	}
}

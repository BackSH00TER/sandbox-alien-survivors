using System;
using System.Collections.Generic;
using System.Linq;

internal static class ForceFieldTests
{
	internal static void Acquisition()
	{
		var recipient = new Recipient();
		var offer = ModifierCatalog.RollOffer(_ => 0, () => 1f);
		Check(offer.Contains(GameModifier.ForceField), "A real rare offer must include the field.");
		var definition = ModifierCatalog.Get(GameModifier.ForceField);
		definition.ApplyTo(recipient);
		Check(recipient.ModifierStacks(GameModifier.ForceField) == 1, "Selection must acquire the typed modifier.");
		Check(!definition.IsAvailable(recipient.ModifierStacks), "The force field is a single pick.");
		var subsequent = ModifierCatalog.RollOffer(recipient.ModifierStacks, () => 1f);
		Check(!subsequent.Contains(GameModifier.ForceField), "Owned fields must not reappear in choices.");
	}

	internal static void HitsAndRecharge()
	{
		var state = ForceFieldState.Charged(capacity: 3);
		for (int hit = 1; hit <= 3; hit++)
		{
			Check(state.TryAbsorb(rechargeSeconds: 8f, next: out state), "All three charged hits must be absorbed.");
			Check(state.Hits == 3 - hit, "Each hit consumes exactly one charge.");
			Check(state.RechargeRemaining == (hit == 3 ? 8f : 0f), "Recharge begins only on depletion.");
		}
		var depleted = state;
		Check(!state.TryAbsorb(rechargeSeconds: 8f, next: out state), "A fourth hit must reach the ordinary pipeline.");
		Check(state == depleted, "Unshielded hits must not restart recharge.");
		state = state.Advance(
			elapsed: 7.999f,
			capacity: 3,
			rechargeSeconds: 8f
		);
		Check(state.Hits == 0, "The shield cannot reactivate before the boundary.");
		var remaining = state.RechargeRemaining;
		state = state.Advance(
			elapsed: remaining,
			capacity: 3,
			rechargeSeconds: 8f
		);
		Check(state == ForceFieldState.Charged(3), "The exact boundary must restore all charges.");
		state.TryAbsorb(rechargeSeconds: 8f, next: out state);
		state = state.Advance(
			elapsed: 100f,
			capacity: 3,
			rechargeSeconds: 8f
		);
		Check(state.Hits == 2, "Partly used shields must not regenerate charges.");
		var reset = new ForceFieldState(0, 8f);
		var resumed = reset.Advance(
			elapsed: 9f,
			capacity: 3,
			rechargeSeconds: 8f
		);
		Check(resumed.Hits == 3 && resumed.RechargeRemaining == 0f, "Long frames after lifecycle reset must recharge once without overflow.");
	}

	internal static void InvalidTuning()
	{
		foreach (var duration in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
		{
			try
			{
				var state = ForceFieldState.Charged(3);
				state.TryAbsorb(rechargeSeconds: duration, next: out _);
			}
			catch (ArgumentOutOfRangeException)
			{
				continue;
			}
			throw new InvalidOperationException("Invalid tuning must be surfaced, not silently disable protection.");
		}
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}

	private sealed class Recipient : IModifierRecipient
	{
		private readonly Dictionary<GameModifier, int> _stacks = new();
		public int ModifierStacks(GameModifier modifier) => _stacks.GetValueOrDefault(modifier);

		public void AddModifierStack(GameModifier modifier)
		{
			_stacks[modifier] = ModifierStacks(modifier) + 1;
		}

		public void IncreaseMaxHealth(float amount)
		{
			throw new InvalidOperationException("Force fields must not change health.");
		}
	}
}

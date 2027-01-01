using System;
using System.Collections.Generic;
using System.Linq;

internal static class PlasmaTests
{
	internal static void Progression()
	{
		var recipient = new Recipient();
		var unlock = ModifierCatalog.Get(GameModifier.PlasmaRounds);
		var chance = ModifierCatalog.Get(GameModifier.PlasmaApplicationChance);
		var damage = ModifierCatalog.Get(GameModifier.PlasmaDamage);
		var rupture = ModifierCatalog.Get(GameModifier.PlasmaRuptureDamage);
		var duration = ModifierCatalog.Get(GameModifier.PlasmaChargeDuration);
		var initialOffer = ModifierCatalog.RollOffer(recipient.ModifierStacks, () => 1f);
		Check(initialOffer.Contains(unlock.Id), "Plasma must be reachable through the existing rare offer bucket alongside the shield.");
		Check(!chance.IsAvailable(recipient.ModifierStacks) && !damage.IsAvailable(recipient.ModifierStacks),
			"Plasma tuning upgrades require the alien-tech unlock.");
		Reject(() => chance.ApplyTo(recipient));
		Reject(() => damage.ApplyTo(recipient));
		Reject(() => rupture.ApplyTo(recipient));
		Reject(() => duration.ApplyTo(recipient));
		unlock.ApplyTo(recipient);
		Reject(() => unlock.ApplyTo(recipient));
		var definition = DamageEffectCatalog.Get(GameDamageType.Plasma);
		var original = definition.Resolve(recipient.ModifierStacks);
		for (int rank = 1; rank <= 4; rank++)
		{
			damage.ApplyTo(recipient);
			if (rank <= 3)
			{
				chance.ApplyTo(recipient);
				rupture.ApplyTo(recipient);
				duration.ApplyTo(recipient);
			}

			var settings = definition.Resolve(recipient.ModifierStacks);
			var expectedChance = MathF.Min(1f, 0.25f + 0.25f * rank);
			var ruptureRanks = Math.Min(rank, 3);
			Near(settings.InstantDamage, 15f + 5f * rank);
			Near(settings.ApplicationChance, expectedChance);
			Near(settings.RuptureDamage, 30f + 10f * ruptureRanks);
			Near(settings.ChargeDuration, 3f + ruptureRanks);
		}

		Reject(() => chance.ApplyTo(recipient));
		Reject(() => damage.ApplyTo(recipient));
		Reject(() => rupture.ApplyTo(recipient));
		Reject(() => duration.ApplyTo(recipient));
		var cappedOffer = ModifierCatalog.RollOffer(recipient.ModifierStacks, () => 1f);
		Check(cappedOffer.All(id => ModifierCatalog.Get(id).EffectType != GameDamageType.Plasma),
			"Capped plasma modifiers must leave the offer pool.");
		Near(original.InstantDamage, 15f);
		Near(original.ApplicationChance, 0.25f);
		Near(original.RuptureDamage, 30f);
		Near(original.ChargeDuration, 3f);
		Check(recipient.ModifierStacks(damage.Id) == 4 && recipient.ModifierStacks(chance.Id) == 3,
			"Rejected picks must not add stacks.");
	}

	internal static void Charges()
	{
		var settings = DamageEffectCatalog.Get(GameDamageType.Plasma).Resolve(_ => 0);
		var charges = new PlasmaInstability();
		Check(!charges.Apply(settings: settings, now: 0f) && charges.Count == 1, "First hit must charge, not rupture.");
		Check(!charges.Apply(settings: settings, now: 1f) && charges.Count == 2, "Second hit must preserve both independent charges.");
		Check(charges.Apply(settings: settings, now: 2f) && charges.Count == 0, "Third hit must rupture and consume all charges.");
		Check(!charges.Apply(settings: settings, now: 2.1f) && charges.Count == 1, "Next hit must start a fresh cycle.");
		charges.Clear();
		charges.Apply(settings: settings, now: 0f);
		charges.Apply(settings: settings, now: 2f);
		charges.Advance(3f);
		Check(charges.Count == 1, "First charge must expire exactly at its lifetime; later hits cannot refresh it.");
		Check(!charges.Apply(settings: settings, now: 3f), "Expired charge must not trigger a rupture.");
		Check(charges.Apply(settings: settings, now: 4f), "Three remaining live charges must rupture.");
		charges.Apply(settings: settings, now: 5f);
		charges.Clear();
		Check(charges.Count == 0, "Death, disable and round-end cleanup must remove all charges.");

		var upgraded = DamageEffectCatalog.Get(GameDamageType.Plasma).Resolve(
			id => id is GameModifier.PlasmaRuptureDamage or GameModifier.PlasmaChargeDuration ? 2 : 0
		);
		var critical = upgraded.WithDamageMultiplier(2f);
		Near(critical.InstantDamage, 30f);
		Near(critical.RuptureDamage, 100f);
		Near(critical.ChargeDuration, 5f);
		charges.Apply(settings: settings, now: 0f);
		charges.Apply(settings: upgraded, now: 1f);
		charges.Advance(3f);
		Check(charges.Count == 1, "Each contributor's duration must stay attached to its own charge.");
		Check(!charges.Apply(settings: critical, now: 4f), "Current settings cannot resurrect another player's expired charge.");
		Check(charges.Apply(settings: critical, now: 5f), "Triggering settings may rupture remaining live shared charges.");
		Check(critical.HasInstability && !critical.IsTimed, "Charges must not become timed damage ticks.");
	}

	internal static void InvalidCharges()
	{
		var charges = new PlasmaInstability();
		var shock = DamageEffectCatalog.Get(GameDamageType.Electricity).Resolve(_ => 0);
		try
		{
			charges.Apply(settings: shock, now: 0f);
			throw new InvalidOperationException("Nonplasma effects must not add charges.");
		}
		catch (ArgumentException)
		{
		}

		Check(charges.Count == 0, "Rejected effects must preserve charge state.");
		foreach (var duration in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
		{
			try
			{
				_ = new DamageEffectSettings(
					type: GameDamageType.Plasma,
					applicationChance: 1f,
					duration: 0f,
					damagePerSecond: 0f,
					maxStacks: 1,
					spreadChance: 0f,
					spreadRadius: 0f,
					instantDamage: 15f,
					ruptureDamage: 30f,
					chargeDuration: duration
				);
				throw new InvalidOperationException("Invalid charge lifetimes must be rejected.");
			}
			catch (ArgumentOutOfRangeException)
			{
			}
		}
	}

	internal static void Rolls()
	{
		var recipient = new Recipient();
		var noEffect = DamageEffectCatalog.Roll(
			getModifierPickCount: recipient.ModifierStacks,
			random: () => throw new InvalidOperationException("No unlock must consume no effect rolls.")
		);
		Check(noEffect == null, "Plasma must not appear without its unlock.");
		var unlock = ModifierCatalog.Get(GameModifier.PlasmaRounds);
		var fireUnlock = ModifierCatalog.Get(GameModifier.FireRounds);
		var shockUnlock = ModifierCatalog.Get(GameModifier.ShockRounds);
		var chance = ModifierCatalog.Get(GameModifier.PlasmaApplicationChance);
		unlock.ApplyTo(recipient);
		var plasmaOnly = Roll(
			recipient: recipient,
			selection: 0f,
			application: 0.24999f
		);
		Check(plasmaOnly?.Type == GameDamageType.Plasma, "Plasma-only rolls must use its chance.");
		var failed = Roll(
			recipient: recipient,
			selection: 1f,
			application: 0.25f
		);
		Check(failed == null, "The plasma chance boundary must fail.");
		fireUnlock.ApplyTo(recipient);
		shockUnlock.ApplyTo(recipient);
		var fire = Roll(
			recipient: recipient,
			selection: 0f,
			application: 0f
		);
		Check(fire?.Type == GameDamageType.Fire, "Fire remains the first equal-weight effect.");
		var shock = Roll(
			recipient: recipient,
			selection: 0.5f,
			application: 0f
		);
		Check(shock?.Type == GameDamageType.Electricity, "Shock remains a separate effect.");
		var plasma = Roll(
			recipient: recipient,
			selection: 1f,
			application: 0.24999f
		);
		Check(plasma?.Type == GameDamageType.Plasma, "Plasma enters the existing single-effect draw.");
		var failedMixed = Roll(
			recipient: recipient,
			selection: 1f,
			application: 0.25f
		);
		Check(failedMixed == null, "Failed plasma must not retry fire or shock.");
		for (int rank = 0; rank < 3; rank++)
		{
			chance.ApplyTo(recipient);
		}

		var guaranteed = Roll(recipient: recipient, selection: 1f);
		Check(guaranteed?.Type == GameDamageType.Plasma, "Guaranteed plasma must skip its chance roll.");
	}

	internal static void Impacts()
	{
		var recipient = new Recipient();
		var unlock = ModifierCatalog.Get(GameModifier.PlasmaRounds);
		var damage = ModifierCatalog.Get(GameModifier.PlasmaDamage);
		var crit = ModifierCatalog.Get(GameModifier.CritChance);
		var plasma = DamageEffectCatalog.Get(GameDamageType.Plasma);
		var fireDefinition = DamageEffectCatalog.Get(GameDamageType.Fire);
		var shockDefinition = DamageEffectCatalog.Get(GameDamageType.Electricity);
		unlock.ApplyTo(recipient);
		damage.ApplyTo(recipient);
		for (int rank = 0; rank < 5; rank++)
		{
			crit.ApplyTo(recipient);
		}

		var bullet = GameShotModifiers.CaptureBullet(recipient.ModifierStacks, () => 0f);
		var rolled = plasma.Resolve(recipient.ModifierStacks);
		var settings = rolled.WithDamageMultiplier(bullet.CriticalDamageMultiplier);
		var hits = new List<float>();
		DamageEffectChain.Apply(
			initialTarget: "enemy",
			settings: settings,
			canHit: _ => true,
			findNext: (_, _) => throw new InvalidOperationException("Plasma must not search for chain targets."),
			hit: (_, amount) => hits.Add(amount),
			random: () => throw new InvalidOperationException("Plasma impacts must not roll more effects.")
		);
		Check(hits.Count == 1, "The real instant-effect executor must apply plasma exactly once.");
		Near(hits[0], 40f);
		Near(rolled.InstantDamage, 20f);
		Check(settings.Type == GameDamageType.Plasma && settings.IsInstant && !settings.IsTimed && !settings.IsExplosion,
			"Critical plasma must remain its own instant damage channel.");
		Check(settings.MaxChains == 0 && settings.SpreadChance == 0f && settings.Duration == 0f && settings.MaxStacks == 1,
			"Modifier stacking must not create timed stacks, chains or spread.");
		var timed = new TimedDamageEffects<string>();
		try
		{
			timed.Apply(
				settings: settings,
				source: "shooter",
				now: 0f
			);
			throw new InvalidOperationException("Plasma cannot be stored as a timed stack.");
		}
		catch (ArgumentException)
		{
		}

		var fire = fireDefinition.Resolve(recipient.ModifierStacks);
		var shock = shockDefinition.Resolve(recipient.ModifierStacks);
		Near(fire.DamagePerSecond, 20f);
		Near(fire.Duration, 5f);
		Near(fire.ApplicationChance, 0.5f);
		Check(fire.MaxStacks == 1, "Plasma ranks cannot increase fire stacks.");
		Near(shock.InstantDamage, 10f);
		Near(shock.ApplicationChance, 0.5f);
		Check(shock.MaxChains == 1, "Plasma ranks cannot increase shock chains.");
		var freshBullet = GameShotModifiers.CaptureBullet(_ => 0, () => 1f);
		Near(freshBullet.CriticalDamageMultiplier, 1f);
		var sections = GameStatCatalog.Sections;
		var plasmaKey = GameStatKeys.DamageDealtByType(GameDamageType.Plasma);
		var plasmaRows = sections.SelectMany(section => section.Rows).Count(row => row.Key == plasmaKey);
		Check(plasmaRows == 1,
			"Plasma damage needs its own scorecard row, not fire or electricity credit.");
		var upgradeRows = sections.Single(section => section.Title == "Upgrades").Rows;
		foreach (var modifier in ModifierCatalog.All.Where(modifier => modifier.EffectType == GameDamageType.Plasma))
		{
			var key = GameStatKeys.ModifierPicked(modifier.Id);
			var count = upgradeRows.Count(row => row.Key == key);
			Check(count == 1, "Each plasma pick must have one stat row for the existing pickup-history pipeline.");
		}
	}

	private static DamageEffectSettings Roll(
		Recipient recipient,
		float selection,
		float? application = null
	)
	{
		var rolls = new Queue<float>();
		rolls.Enqueue(selection);
		if (application.HasValue)
		{
			rolls.Enqueue(application.Value);
		}
		var result = DamageEffectCatalog.Roll(recipient.ModifierStacks, () => rolls.Dequeue());
		Check(rolls.Count == 0, "Only selection and the selected effect's chance may consume rolls.");
		return result;
	}

	private sealed class Recipient : IModifierRecipient
	{
		private readonly Dictionary<GameModifier, int> _stacks = new();

		public int ModifierStacks(GameModifier modifier)
		{
			return _stacks.GetValueOrDefault(modifier);
		}

		public void AddModifierStack(GameModifier modifier)
		{
			_stacks[modifier] = ModifierStacks(modifier) + 1;
		}

		public void IncreaseMaxHealth(float amount)
		{
			throw new InvalidOperationException("Plasma modifiers must not heal.");
		}
	}

	private static void Reject(Action action)
	{
		try
		{
			action();
		}
		catch (InvalidOperationException)
		{
			return;
		}

		throw new InvalidOperationException("Locked or capped plasma picks must fail.");
	}

	private static void Near(float actual, float expected)
	{
		Check(MathF.Abs(actual - expected) < 0.0001f, $"Expected {expected}, got {actual}.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

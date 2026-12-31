using System;

internal static class WeaponRecoilTests
{
	internal static void Cycle()
	{
		var recoil = new WeaponRecoil();
		Check(recoil.Amount(5f) == 0f, "A weapon that has not fired must not kick.");

		recoil.Fire(5f);
		var peakTime = 5f + WeaponRecoil.SnapDuration;
		var endTime = peakTime + WeaponRecoil.RecoverDuration;
		Check(recoil.Amount(5f) == 0f, "The kick must start from the aiming pose.");
		Check(recoil.Amount(peakTime) > 0.99f, "The kick must reach its peak after the snap.");
		var previous = 1f;
		for (var step = 1; step <= 10; step++)
		{
			var amount = recoil.Amount(peakTime + WeaponRecoil.RecoverDuration * step / 10f);
			Check(amount < previous, "The kick must keep easing back after its peak.");
			previous = amount;
		}

		Check(recoil.Amount(endTime + 0.01f) == 0f, "The weapon must return fully to the aiming pose.");
	}

	internal static void RapidFire()
	{
		var recoil = new WeaponRecoil();
		var time = 0f;
		for (var shot = 0; shot < 20; shot++)
		{
			var before = recoil.Amount(time);
			recoil.Fire(time);
			var after = recoil.Amount(time);
			Check(MathF.Abs(after - before) < 0.001f, "Firing during recovery must not make the weapon jump.");
			for (var step = 0; step < 10; step++)
			{
				time += 0.01f;
				var amount = recoil.Amount(time);
				Check(amount >= 0f && amount <= 1.001f, "Rapid fire must not build up beyond a full kick.");
			}
		}
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new Exception(message);
		}
	}
}

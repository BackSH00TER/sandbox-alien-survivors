using System;
using System.IO;

internal static class SentryTests
{
	internal static void Placement()
	{
		var origin = Vector3.Zero;
		Check(!SentryRules.IsWithinReach(origin, Vector3.Forward * 63f), "Reject overlap with the deploying player.");
		Check(SentryRules.IsWithinReach(origin, Vector3.Forward * 64f), "Minimum distance is inclusive.");
		Check(SentryRules.IsWithinReach(origin, Vector3.Forward * 240f), "Maximum distance is inclusive.");
		Check(!SentryRules.IsWithinReach(origin, Vector3.Forward * 241f), "Reject remote placement.");
		Check(!SentryRules.IsWithinReach(origin, Vector3.Forward * 100f + Vector3.Up * 49f), "Reject another floor.");
		Check(SentryRules.IsWithinReach(origin, Vector3.Forward * 100f + Vector3.Up * 48f), "Allow reachable steps.");
		foreach (var invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
		{
			var position = new Vector3(
				x: invalid,
				y: 100f,
				z: 0f
			);
			Check(!SentryRules.IsWithinReach(origin, position), "Nonfinite requests must never reach physics.");
		}

		Check(SentryRules.IsSupported(
			hit: true,
			startedSolid: false,
			normal: Vector3.Up,
			heightDifference: 6f
		), "Support tolerance is inclusive.");
		Check(!SentryRules.IsSupported(
			hit: false,
			startedSolid: false,
			normal: Vector3.Up,
			heightDifference: 0f
		), "A missing footprint corner is a ledge, not support.");
		Check(!SentryRules.IsSupported(
			hit: true,
			startedSolid: true,
			normal: Vector3.Up,
			heightDifference: 0f
		), "Reject solid starts.");
		Check(!SentryRules.IsSupported(
			hit: true,
			startedSolid: false,
			normal: Vector3.Forward,
			heightDifference: 0f
		), "Walls cannot support sentries.");
		Check(!SentryRules.IsSupported(
			hit: true,
			startedSolid: false,
			normal: Vector3.Up,
			heightDifference: 6.01f
		), "Uneven footprint cannot support sentries.");
	}

	internal static void AuthorityAndLifecycle()
	{
		var deploymentPath = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "SentrySources",
			path3: "GameSentryDeployment.cs"
		);
		var deployment = File.ReadAllText(deploymentPath);
		var inputStart = deployment.IndexOf("public void UpdateInput()", StringComparison.Ordinal);
		var inputEnd = deployment.IndexOf("private void EnsurePreview()", StringComparison.Ordinal);
		var input = deployment[inputStart..inputEnd];
		var deploy = input.IndexOf("Input.Pressed(\"DeploySentry\")", StringComparison.Ordinal);
		var reload = input.IndexOf("Input.Pressed(\"Reload\")", StringComparison.Ordinal);
		Check(deploy >= 0 && reload > deploy
			&& input.Contains("|| (_player.PendingModifierChoices <= 0 && Input.Pressed(\"Reload\"))", StringComparison.Ordinal)
			&& !input.Contains("_player.PendingModifierChoices > 0", StringComparison.Ordinal),
			"The dedicated action must allow placement with modifier choices open; the legacy Reload alias must not also toggle placement while rerolling.");
		var controls = ReadSource("GameSentryControls.razor");
		Check(controls.Contains("Action=\"DeploySentry\"", StringComparison.Ordinal)
			&& !controls.Contains("PendingModifierChoices", StringComparison.Ordinal)
			&& !controls.Contains("Action=\"Reload\"", StringComparison.Ordinal),
			"Sentry prompts must remain visible during modifier choices and advertise the independent placement action.");
		Check(ReadSource("GameGrenadeHud.razor").Contains("<GameSentryControls />", StringComparison.Ordinal)
			&& !ReadSource("GameHUD.razor").Contains("<GameSentryControls />", StringComparison.Ordinal)
			&& controls.Contains("@(_deployment.HasKit ? 1 : 0)", StringComparison.Ordinal)
			&& controls.Contains("@(_deployment.HasKit ? \"\" : \"empty\")", StringComparison.Ordinal)
			&& controls.Contains("value1: _deployment?.HasKit", StringComparison.Ordinal),
			"The sentry slot must share the grenade HUD row once and refresh its carried count and empty state.");
		var pauseGuard = input.IndexOf("GamePauseMenu.IsOpen", StringComparison.Ordinal);
		Check(pauseGuard >= 0 && reload > pauseGuard,
			"The pause menu must suppress placement even when a multiplayer round keeps running.");
		var requestStart = deployment.IndexOf("[Rpc.Host(NetFlags.OwnerOnly)]", StringComparison.Ordinal);
		var requestEnd = deployment.IndexOf("private void CancelPreview()", StringComparison.Ordinal);
		Check(requestStart >= 0 && requestEnd > requestStart, "Placement must be an owner-only host RPC.");
		var request = deployment[requestStart..requestEnd];
		Check(request.Contains("!Networking.IsHost || !HasKit || revision != KitRevision", StringComparison.Ordinal)
			&& request.Contains("!TryFindPlacement(requested, out var ground)", StringComparison.Ordinal),
			"The host must reject missing kits, stale requests and invalid geometry.");
		Check(!request.Contains("IsProxy", StringComparison.Ordinal),
			"Host handling must accept an owning remote client's player object, which is a proxy on the host.");
		var spawn = request.IndexOf("GameSentry.Spawn(ground, _player)", StringComparison.Ordinal);
		var successGuard = request.IndexOf("if (!sentry.IsValid())", StringComparison.Ordinal);
		var consume = request.IndexOf("HasKit = false;", StringComparison.Ordinal);
		Check(spawn >= 0 && successGuard > spawn && consume > successGuard,
			"Placement must check successful network spawn before consuming the kit.");

		var sentryPath = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "SentrySources",
			path3: "GameSentry.cs"
		);
		var sentry = File.ReadAllText(sentryPath);
		var fixedStart = sentry.IndexOf("protected override void OnFixedUpdate()", StringComparison.Ordinal);
		var deathStart = sentry.IndexOf("protected override void OnHealthDepleted()", StringComparison.Ordinal);
		var fixedUpdate = sentry[fixedStart..deathStart];
		var authority = fixedUpdate.IndexOf("if (!Networking.IsHost || IsProxy)", StringComparison.Ordinal);
		var expiry = fixedUpdate.IndexOf("Age >= LifetimeSeconds", StringComparison.Ordinal);
		var fire = fixedUpdate.IndexOf("GameWeaponProjectile.SpawnAlly(", StringComparison.Ordinal);
		Check(authority >= 0 && expiry > authority && fire > expiry,
			"Only the host can operate a sentry, after lifetime and cleanup checks.");
		Check(fixedUpdate.Contains("!Deployer.IsValid() || !Deployer.Active", StringComparison.Ordinal)
			&& fixedUpdate.Contains("RoundManager.State != GameState.InProgress", StringComparison.Ordinal)
			&& fixedUpdate.Contains("Health <= 0f", StringComparison.Ordinal),
			"Disconnected/inactive owners, round end and zero health remove sentries.");
		var death = sentry[deathStart..];
		Check(death.Contains("GameObject.Destroy();", StringComparison.Ordinal)
			&& !death.Contains("GameLootPickup.Spawn(", StringComparison.Ordinal)
			&& !death.Contains("GameExperienceOrb.Spawn(", StringComparison.Ordinal)
			&& !death.Contains("AddKit(", StringComparison.Ordinal),
			"Sentry death removes the object without spawning a second reward or refund.");
		Check(death.Contains("GameExplosionEffect.Apply(", StringComparison.Ordinal)
			&& death.Contains("attacker: null,", StringComparison.Ordinal)
			&& death.Contains("destroyOriginAfterExplosion: true", StringComparison.Ordinal)
			&& death.Contains("blast.NetworkSpawn()", StringComparison.Ordinal),
			"Damage destruction must leave a replicated neutral shared blast that can hurt enemies and players and cleans itself up.");
		Check(!fixedUpdate.Contains("GameExplosionEffect.Apply(", StringComparison.Ordinal)
			&& !sentry.Contains("override void OnDestroy()", StringComparison.Ordinal),
			"Timer expiry, round cleanup and disconnect removal must not trigger destruction damage.");
	}

	internal static void DebugGrant()
	{
		var player = ReadSource("GamePlayer.cs").Replace("\r\n", "\n");
		var isOwnerOnly = player.Contains("[Rpc.Host(NetFlags.OwnerOnly)]\n\tpublic void DebugGiveSentryKit()", StringComparison.Ordinal);
		Check(isOwnerOnly, "A sentry debug grant must run on the host for the requesting owner.");

		var tools = ReadSource("GameDebugTools.cs");
		Check(tools.Contains("ILootCollector collector = player;", StringComparison.Ordinal)
			&& tools.Contains("collector.AddSentryKit();", StringComparison.Ordinal),
			"Debug grants must reuse inventory authority, active-round validation, carry limits and revision tracking.");

		var panel = ReadSource("GameDebugPanel.razor");
		Check(panel.Contains("disabled=\"@(!CanGiveSentryKit)\" onclick=@GiveSentryKit", StringComparison.Ordinal)
			&& panel.Contains("_player.DebugGiveSentryKit();", StringComparison.Ordinal)
			&& panel.Contains("_player.GetComponent<GameSentryDeployment>()?.HasKit != true", StringComparison.Ordinal)
			&& panel.Contains("value8: CanGiveSentryKit", StringComparison.Ordinal),
			"The grant button must disable when full and refresh when the carried kit changes.");
	}

	private static string ReadSource(string name)
	{
		var path = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "SentrySources",
			path3: name
		);
		return File.ReadAllText(path);
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

using System;
using System.IO;

internal static class TargetHealthbarTests
{
	public static void Enemies()
	{
		foreach (var kind in Enum.GetValues<GameEnemyKind>())
		{
			var isShown = GameTargetHealthbarRules.ShowsEnemy(kind, isMiniboss: false);
			Check(isShown == (kind == GameEnemyKind.Boss), "Only bosses have a healthbar by default.");
			var isMinibossShown = GameTargetHealthbarRules.ShowsEnemy(kind, isMiniboss: true);
			Check(isMinibossShown, "A marked miniboss keeps its combat kind but gains a healthbar.");
		}
	}

	public static void Health()
	{
		CheckHealth(
			health: 1000f,
			maxHealth: 1000f,
			expected: 1f
		);
		CheckHealth(
			health: 375f,
			maxHealth: 1000f,
			expected: 0.375f
		);
		CheckHealth(
			health: 375f,
			maxHealth: 1500f,
			expected: 0.25f
		);
		CheckHealth(
			health: 0.25f,
			maxHealth: 1000f,
			expected: 0.00025f
		);
		CheckHealth(
			health: 120f,
			maxHealth: 100f,
			expected: 1f
		);
		foreach (var invalid in new[] { 0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
		{
			var hasHealth = GameTargetHealthbarRules.TryGetHealthFraction(
				health: invalid,
				maxHealth: 100f,
				fraction: out var fraction
			);
			Check(!hasHealth && fraction == 0f, "Dead or invalid health must not render.");
			var hasMaximum = GameTargetHealthbarRules.TryGetHealthFraction(
				health: 100f,
				maxHealth: invalid,
				fraction: out fraction
			);
			Check(!hasMaximum && fraction == 0f, "An invalid maximum must not produce a fake healthbar.");
		}
	}

	public static void Visibility()
	{
		var center = new Vector2(0.5f, 0.5f);
		var isCenterOnScreen = GameTargetHealthbarRules.IsOnScreen(center, forwardDistance: 1f);
		Check(isCenterOnScreen, "In-front, on-screen anchors are visible.");
		foreach (var forwardDistance in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
		{
			var isOnScreen = GameTargetHealthbarRules.IsOnScreen(center, forwardDistance);
			Check(!isOnScreen, "Behind-camera or invalid anchors must be hidden.");
		}

		foreach (var screenPosition in new[]
		{
			new Vector2(-0.001f, 0.5f),
			new Vector2(1.001f, 0.5f),
			new Vector2(0.5f, -0.001f),
			new Vector2(0.5f, 1.001f),
			new Vector2(float.NaN, 0.5f),
			new Vector2(0.5f, float.PositiveInfinity)
		})
		{
			var isOnScreen = GameTargetHealthbarRules.IsOnScreen(screenPosition, forwardDistance: 1f);
			Check(!isOnScreen, "Offscreen or non-finite projections must be hidden, not clamped to an edge.");
		}
	}

	public static void Wiring()
	{
		var entity = ReadSource("GameEntity.cs");
		var syncsHealth = entity.Contains("[Sync(SyncFlags.FromHost)] public float Health");
		var syncsMaxHealth = entity.Contains("Sync(SyncFlags.FromHost)] public virtual float MaxHealth");
		Check(syncsHealth, "Current health must remain host-replicated.");
		Check(syncsMaxHealth, "Custom maximum health must remain host-replicated.");

		var enemy = ReadSource("GameEnemy.cs");
		var syncsMiniboss = enemy.Contains("[Property, Sync(SyncFlags.FromHost), Description(\"Shows an above-target healthbar")
			&& enemy.Contains("public bool IsMiniboss");
		Check(syncsMiniboss, "Miniboss presentation must be configurable and replicated to peers.");

		var view = ReadSource("GameTargetHealthbars.razor");
		var sharedView = ReadSource("GameHealthbar.razor");
		var playerView = ReadSource("GamePlayerHealthbar.razor");
		var sharesPresentation = view.Contains("<GameHealthbar Position=\"@target.Position\"")
			&& playerView.Contains("<GameHealthbar Position=\"@_screenPosition\"")
			&& !view.Contains("<div class=\"bar\">") && !playerView.Contains("<div class=\"bar\">");
		Check(sharesPresentation, "Player and hostile wrappers must reuse the same health/armor visual rather than duplicate its markup.");
		var preservesPlayerPolicy = playerView.Contains("[Property] public GamePlayer Player")
			&& playerView.Contains("Player.IsDead || Player.IsRoundOver")
			&& playerView.Contains("Player.WorldPosition + Vector3.Up * 90f")
			&& sharedView.Contains("Kind == \"player\" ? System.MathF.Floor(value) : value");
		Check(preservesPlayerPolicy, "The existing prefab property, player visibility, anchor and whole-number display must remain supported.");
		var clearsTargets = view.Contains("_targets.Clear();");
		Check(clearsTargets, "Each tick must discard removed/destroyed target entries.");
		var guardsSceneAndRound = view.Contains("!scene.IsValid() || !scene.Camera.IsValid()")
			&& view.Contains("manager.State != GameState.InProgress");
		Check(guardsSceneAndRound, "Unavailable scenes/cameras and ended rounds must hide bars.");
		var guardsTargetLifecycle = view.Contains("!enemy.IsValid() || !enemy.Active || !enemy.CanTakeDamage")
			&& view.Contains("!ship.IsValid() || !ship.Active || !ship.CanTakeDamage")
			&& view.Contains("!sentry.IsValid() || !sentry.Active || !sentry.CanTakeDamage")
			&& view.Contains("!survivor.IsValid() || !survivor.Active || !survivor.CanTakeDamage");
		Check(guardsTargetLifecycle, "Disabled, dead, and invulnerable targets must not produce bars.");
		var selectsDamageableTypes = view.Contains("scene.GetAllComponents<GameEnemy>()")
			&& view.Contains("scene.GetAllComponents<GameDropship>()")
			&& view.Contains("scene.GetAllComponents<GameSentry>()")
			&& view.Contains("entity: sentry,")
			&& view.Contains("label: \"SENTRY\"")
			&& view.Contains("kind: \"sentry\"")
			&& view.Contains("scene.GetAllComponents<GameSurvivor>()")
			&& view.Contains("entity: survivor,")
			&& view.Contains("label: \"SURVIVOR\"")
			&& view.Contains("kind: \"survivor\"")
			&& !view.Contains("GameWeaponAirdrop");
		Check(selectsDamageableTypes, "Show eligible hostile targets and allied sentries using real entity vitals, never fake support-aircraft health.");
		var usesTestedRules = view.Contains("GameTargetHealthbarRules.ShowsEnemy(enemy.Kind, enemy.IsMiniboss)")
			&& view.Contains("GameTargetHealthbarRules.TryGetHealthFraction")
			&& view.Contains("GameTargetHealthbarRules.IsOnScreen");
		Check(usesTestedRules, "The HUD must use the tested selection, health, and projection rules.");
		var usesRealHealth = view.Contains("var health = entity.Health;")
			&& view.Contains("var maxHealth = entity.MaxHealth;")
			&& view.Contains("Health=\"@target.Health\"")
			&& view.Contains("MaxHealth=\"@target.MaxHealth\"")
			&& sharedView.Contains("HealthText(Health)")
			&& sharedView.Contains("HealthText(MaxHealth)")
			&& sharedView.Contains("Percent(HealthFraction)")
			&& sharedView.Contains("GameTargetHealthbarRules.TryGetHealthFraction");
		Check(usesRealHealth, "The fill and current/max text must use actual target health snapshots.");
		var syncsArmor = entity.Contains("Sync(SyncFlags.FromHost), Description(\"Current armor.")
			&& entity.Contains("public int Armor");
		Check(syncsArmor, "Target armor must remain host-replicated.");
		var showsRealArmor = view.Contains("public int Armor;")
			&& view.Contains("Armor = entity.Armor,")
			&& view.Contains("Armor=\"@target.Armor\"")
			&& playerView.Contains("Armor=\"@Player.Armor\"")
			&& sharedView.Contains("<div class=\"target-armor\">Armor: @Armor</div>")
			&& view.Contains("hash.Add(target.Armor);")
			&& sharedView.Contains("value4: Armor");
		Check(showsRealArmor, "Target vitals must display current armor separately and refresh when armor changes without health damage.");
		var rendersOnPeers = !view.Contains("Networking.IsHost") && !view.Contains("IsProxy");
		Check(rendersOnPeers, "Remote peers must render the same synchronized target health.");

		var dropship = ReadSource("GameDropship.cs");
		var damageableDropship = dropship.Contains("class GameDropship : GameEntity")
			&& dropship.Contains("CanTakeDamage => Landed && Health > 0f");
		Check(damageableDropship, "Only landed, living hostile dropships are damageable.");
		var supportAircraft = ReadSource("GameWeaponAirdrop.cs");
		var supportHasNoHealth = supportAircraft.Contains("class GameWeaponAirdrop : Component");
		Check(supportHasNoHealth, "Support airdrops do not have a GameEntity health lifecycle.");
		var hud = ReadSource("GameHUD.razor");
		var mountedInHud = hud.Contains("<GameTargetHealthbars />");
		Check(mountedInHud, "The target-health component must be mounted in the gameplay HUD.");
		var healthbarIndex = hud.IndexOf("<GameTargetHealthbars />", StringComparison.Ordinal);
		foreach (var anchor in new[] { "<GameModifierInventory />", "<GamePickupPrompt />", "<GameWeaponCrateMarkers />" })
		{
			var anchorIndex = hud.IndexOf(anchor, StringComparison.Ordinal);
			Check(anchorIndex >= 0 && anchorIndex < healthbarIndex, "Target healthbars must follow inventory, pickup prompts, and crate markers to preserve equal-z paint order.");
		}
	}

	private static string ReadSource(string name)
	{
		var path = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "HealthbarSources",
			path3: name
		);
		return File.ReadAllText(path);
	}

	private static void CheckHealth(
		float health,
		float maxHealth,
		float expected
	)
	{
		var visible = GameTargetHealthbarRules.TryGetHealthFraction(
			health: health,
			maxHealth: maxHealth,
			fraction: out var actual
		);
		var error = MathF.Abs(actual - expected);
		Check(visible && error < 0.00001f, "Health must use the current maximum and clamp only the fill.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

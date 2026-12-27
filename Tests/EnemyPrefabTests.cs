using System;
using System.IO;
using System.Linq;
using System.Text.Json;

internal static class EnemyPrefabTests
{
	public static void Variants()
	{
		CheckPrefab(
			fileName: "game_enemy.prefab",
			type: "GameEnemy",
			health: 30f,
			experience: 1,
			scale: "1,1,1",
			modelName: "model_enemy_basic",
			hitboxShape: "Box"
		);
		CheckPrefab(
			fileName: "game_enemy_ranged.prefab",
			type: "GameEnemyRanged",
			health: 30f,
			experience: 4,
			scale: "1,1,1",
			modelName: "model_enemy_ranged",
			hitboxShape: "Box"
		);
		CheckPrefab(
			fileName: "game_enemy_exploding.prefab",
			type: "GameEnemyExploding",
			health: 30f,
			experience: 1,
			scale: "1,1,1",
			modelName: "model_enemy_exploding",
			hitboxShape: "Cylinder"
		);
		CheckPrefab(
			fileName: "game_enemy_boss.prefab",
			type: "GameEnemyBoss",
			health: 1000f,
			experience: 0,
			scale: "1.8,1.8,1.8",
			modelName: "model_enemy_boss",
			hitboxShape: "Box"
		);
	}

	public static void SpawnerReferences()
	{
		var path = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "EnemyPrefabs",
			path3: "game.scene"
		);
		var json = File.ReadAllText(path);
		using var document = JsonDocument.Parse(json);
		var spawner = document.RootElement.GetProperty("GameObjects").EnumerateArray()
			// Prefab instances store only their overrides, so they have no component list.
			.Where(gameObject => gameObject.TryGetProperty("Components", out _))
			.SelectMany(gameObject => gameObject.GetProperty("Components").EnumerateArray())
			.Single(component => component.GetProperty("__type").GetString() == "GameEnemySpawner");
		var maxEnemies = spawner.GetProperty("MaxEnemies").GetInt32();
		Check(maxEnemies == 300,
			"The gameplay spawner must cap living regular enemies at 300.");
		CheckReference(
			spawner: spawner,
			property: "EnemyPrefab",
			fileName: "game_enemy.prefab"
		);
		CheckReference(
			spawner: spawner,
			property: "RangedEnemyPrefab",
			fileName: "game_enemy_ranged.prefab"
		);
		CheckReference(
			spawner: spawner,
			property: "ExplodingEnemyPrefab",
			fileName: "game_enemy_exploding.prefab"
		);
		CheckReference(
			spawner: spawner,
			property: "BossPrefab",
			fileName: "game_enemy_boss.prefab"
		);
	}

	public static void PlayerLocomotion()
	{
		foreach (var fileName in new[] { "game_player.prefab", "lobby_player.prefab" })
		{
			var path = Path.Combine(
				path1: AppContext.BaseDirectory,
				path2: "EnemyPrefabs",
				path3: fileName
			);
			var json = File.ReadAllText(path);
			using var document = JsonDocument.Parse(json);
			var root = document.RootElement.GetProperty("RootObject");
			CheckLocomotion(
				root: root,
				fileName: fileName,
				directional: true
			);

			if (fileName == "game_player.prefab")
			{
				var controller = root.GetProperty("Components").EnumerateArray()
					.Single(component => component.GetProperty("__type").GetString() == "Sandbox.PlayerController");
				Check(controller.GetProperty("AimStrengthBody").GetSingle() == 0f,
					"game_player.prefab must let CharacterLocomotion control body and upper-body rotation separately.");
			}
		}
	}

	private static void CheckPrefab(
		string fileName,
		string type,
		float health,
		int experience,
		string scale,
		string modelName,
		string hitboxShape
	)
	{
		var path = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "EnemyPrefabs",
			path3: fileName
		);
		var json = File.ReadAllText(path);
		using var document = JsonDocument.Parse(json);
		var root = document.RootElement.GetProperty("RootObject");
		var components = root.GetProperty("Components").EnumerateArray().ToArray();
		var enemies = components.Where(component =>
		{
			var componentType = component.GetProperty("__type").GetString();
			return componentType is "GameEnemy" or "GameEnemyRanged" or "GameEnemyExploding" or "GameEnemyBoss";
		}).ToArray();
		Check(enemies.Length == 1, $"{fileName} must contain exactly one enemy component.");
		var enemy = enemies[0];
		Check(enemy.GetProperty("__type").GetString() == type, $"{fileName} has the wrong enemy type.");
		Check(enemy.GetProperty("MaxHealth").GetSingle() == health, $"{fileName} changed its health tuning.");
		Check(enemy.GetProperty("ExperienceDrop").GetInt32() == experience, $"{fileName} changed its XP reward.");
		Check(root.GetProperty("Scale").GetString() == scale, $"{fileName} changed its authored scale.");
		Check(root.GetProperty("Enabled").GetBoolean(), $"{fileName} must be enabled.");
		var controllerId = enemy.GetProperty("Controller").GetProperty("component_id").GetString();
		var controller = components.Single(component => component.GetProperty("__guid").GetString() == controllerId);
		var controllerType = controller.GetProperty("__type").GetString();
		Check(controllerType == "Sandbox.PlayerController",
			$"{fileName} must reference its own player controller.");
		CheckLocomotion(
			root: root,
			fileName: fileName,
			directional: false
		);
		var rendererObjectId = controller.GetProperty("Renderer").GetProperty("go").GetString();
		var rendererId = controller.GetProperty("Renderer").GetProperty("component_id").GetString();
		var rendererObject = root.GetProperty("Children").EnumerateArray()
			.Single(child => child.GetProperty("__guid").GetString() == rendererObjectId);
		var renderer = rendererObject.GetProperty("Components").EnumerateArray()
			.Single(component => component.GetProperty("__guid").GetString() == rendererId);
		var model = renderer.GetProperty("Model");
		Check(model.GetProperty("Path").GetString() == $"models/enemies/{modelName}.vmdl",
			$"{fileName} must reference its own enemy model.");
		var metadataPath = Path.Combine(
			path1: AppContext.BaseDirectory,
			path2: "EnemyModels",
			path3: $"{modelName}.vmdl.meta"
		);
		var metadataJson = File.ReadAllText(metadataPath);
		using var metadata = JsonDocument.Parse(metadataJson);
		var assetId = metadata.RootElement.GetProperty("guid").GetGuid();
		Check(model.GetProperty("Id").GetGuid() == assetId,
			$"{fileName} model identity must match its asset metadata, not the old model.");
		CheckHitbox(
			root: root,
			rendererObject: rendererObject,
			fileName: fileName,
			shape: hitboxShape
		);
	}

	private static void CheckHitbox(
		JsonElement root,
		JsonElement rendererObject,
		string fileName,
		string shape
	)
	{
		// On the renderer object, the hitbox turns with the visible model.
		var hitbox = rendererObject.GetProperty("Components").EnumerateArray()
			.Single(component => component.GetProperty("__type").GetString() == "Sandbox.ManualHitbox");
		Check(hitbox.GetProperty("__enabled").GetBoolean(), $"{fileName} must enable its hitbox.");
		Check(hitbox.GetProperty("Shape").GetString() == shape, $"{fileName} has the wrong hitbox shape.");
		var targetId = hitbox.GetProperty("Target").GetProperty("go").GetString();
		Check(targetId == root.GetProperty("__guid").GetString(),
			$"{fileName} hitbox must report the enemy root, so hits and pierce filters resolve to the enemy.");

		// Engine hitboxes ignore object scale, so these sizes are world units even on scaled models.
		// A box stores its center and size; a cylinder stores its two end points.
		var first = ParseVector(value: hitbox.GetProperty("CenterA").GetString());
		var second = ParseVector(value: hitbox.GetProperty("CenterB").GetString());
		var bottom = shape == "Box" ? first[2] - second[2] / 2f : first[2];
		var top = shape == "Box" ? first[2] + second[2] / 2f : second[2];
		Check(bottom <= 0f && top > 36f, $"{fileName} hitbox must cross the bullet collision height.");
	}

	private static float[] ParseVector(string value)
	{
		return value.Split(',')
			.Select(part => float.Parse(part, System.Globalization.CultureInfo.InvariantCulture))
			.ToArray();
	}

	private static void CheckLocomotion(
		JsonElement root,
		string fileName,
		bool directional
	)
	{
		var components = root.GetProperty("Components").EnumerateArray().ToArray();
		var controller = components.Single(component => component.GetProperty("__type").GetString() == "Sandbox.PlayerController");
		var locomotion = components.Single(component => component.GetProperty("__type").GetString() == "CharacterLocomotion");
		var controllerId = controller.GetProperty("__guid").GetString();
		var locomotionControllerId = locomotion.GetProperty("Controller").GetProperty("component_id").GetString();
		Check(locomotionControllerId == controllerId, $"{fileName} locomotion must reference its player controller.");
		Check(locomotion.GetProperty("DirectionalMovement").GetBoolean() == directional,
			$"{fileName} has incorrect locomotion direction settings.");
		var rendererObjectId = controller.GetProperty("Renderer").GetProperty("go").GetString();
		var rendererId = controller.GetProperty("Renderer").GetProperty("component_id").GetString();
		var rendererObject = root.GetProperty("Children").EnumerateArray()
			.Single(child => child.GetProperty("__guid").GetString() == rendererObjectId);
		var renderer = rendererObject.GetProperty("Components").EnumerateArray()
			.Single(component => component.GetProperty("__guid").GetString() == rendererId);
		Check(!renderer.GetProperty("UseAnimGraph").GetBoolean(),
			$"{fileName} must play locomotion sequences without the Citizen animation graph.");
		Check(renderer.GetProperty("Sequence").GetProperty("Name").GetString() == "idle",
			$"{fileName} must start with its idle sequence.");
	}

	private static void CheckReference(
		JsonElement spawner,
		string property,
		string fileName
	)
	{
		var reference = spawner.GetProperty(property).GetProperty("prefab").GetString();
		Check(reference == $"prefabs/{fileName}", $"The gameplay spawner must reference {fileName}.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}

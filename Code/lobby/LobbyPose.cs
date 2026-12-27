/// <summary>Direction of one arm. X is forward, Y is outward from the body and Z is up.</summary>
public sealed record LobbyArmPose(Vector3 Upper, Vector3 Lower);

/// <summary>One lobby stance, layered over the idle animation. An arm left null keeps its idle motion.</summary>
public sealed class LobbyPose
{
	public string Name { get; init; }
	public LobbyArmPose RightArm { get; init; }
	public LobbyArmPose LeftArm { get; init; }

	/// <summary>Body-space head turn. Positive yaw looks to the character's left.</summary>
	public Angles Head { get; init; }

	/// <summary>Body-space torso lean.</summary>
	public Angles Torso { get; init; }

	/// <summary>Degrees each raised forearm rocks from side to side.</summary>
	public float ForearmSwing { get; init; }

	private static readonly LobbyArmPose HandOnHip = new(
		Upper: new Vector3(
			-0.25f,
			0.8f,
			-0.6f
		),
		Lower: new Vector3(
			0.45f,
			-0.65f,
			-0.5f
		)
	);

	private static readonly LobbyArmPose Raised = new(
		Upper: new Vector3(
			0.1f,
			0.85f,
			0.5f
		),
		Lower: new Vector3(
			0.1f,
			0.25f,
			1f
		)
	);

	private static readonly LobbyPose[] All =
	{
		new()
		{
			Name = "Hands on hips",
			RightArm = HandOnHip,
			LeftArm = HandOnHip,
			Torso = new Angles(
				-4f,
				0f,
				0f
			)
		},
		new()
		{
			Name = "Salute",
			RightArm = new LobbyArmPose(
				Upper: new Vector3(
					0.35f,
					0.9f,
					0.3f
				),
				Lower: new Vector3(
					0.35f,
					-0.35f,
					0.9f
				)
			),
			Head = new Angles(
				-4f,
				0f,
				0f
			)
		},
		new()
		{
			Name = "Wave",
			RightArm = Raised,
			LeftArm = HandOnHip,
			Head = new Angles(
				0f,
				0f,
				8f
			),
			ForearmSwing = 18f
		},
		new()
		{
			Name = "Point at the UFO",
			RightArm = new LobbyArmPose(
				Upper: new Vector3(
					-0.3f,
					0.9f,
					0.4f
				),
				Lower: new Vector3(
					-0.3f,
					0.9f,
					0.5f
				)
			),
			Head = new Angles(
				-8f,
				-40f,
				0f
			),
			Torso = new Angles(
				0f,
				-10f,
				0f
			)
		},
		new()
		{
			Name = "Cheer",
			RightArm = Raised,
			LeftArm = Raised,
			Head = new Angles(
				-10f,
				0f,
				0f
			),
			ForearmSwing = 8f
		}
	};

	public static int Count => All.Length;

	/// <summary>Pose for a lobby slot. Slots beyond the last pose start again from the first.</summary>
	public static LobbyPose ForSlot(int slot)
	{
		var index = System.Math.Abs(slot) % All.Length;
		return All[index];
	}
}

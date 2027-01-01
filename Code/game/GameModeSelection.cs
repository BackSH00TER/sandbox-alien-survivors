using Sandbox;

/// <summary>Lobby metadata survives scene changes and is available to late joiners and a replacement host.</summary>
public static class GameModeSelection
{
	private const string ModeKey = "round_mode";

	public static GameMode Selected => Networking.GetData(ModeKey, "survival") == "extraction"
		? GameMode.Extraction
		: GameMode.Survival;

	public static void Select(GameMode mode)
	{
		if (!Networking.IsHost || !System.Enum.IsDefined(mode))
		{
			return;
		}

		Networking.SetData(ModeKey, mode == GameMode.Extraction ? "extraction" : "survival");
	}
}

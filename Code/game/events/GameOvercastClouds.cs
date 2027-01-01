using System;

/// <summary>Seamless low-frequency transmission texture, uploaded once per weather occurrence.</summary>
public static class GameOvercastClouds
{
	public const int TextureSize = 128;

	public static float ShadowStrengthAt(float elapsedSeconds)
	{
		var envelope = GameFogEnvelope.StrengthAt(elapsedSeconds: elapsedSeconds);
		return 0.55f * envelope;
	}

	public static byte[] CreatePixels()
	{
		var pixels = new byte[TextureSize * TextureSize * 4];
		for (var y = 0; y < TextureSize; y++)
		{
			for (var x = 0; x < TextureSize; x++)
			{
				var u = x * MathF.Tau / TextureSize;
				var v = y * MathF.Tau / TextureSize;
				var cloud = MathF.Sin(u + MathF.Cos(v)) * 0.5f
					+ MathF.Cos(2f * v - MathF.Sin(u)) * 0.3f
					+ MathF.Sin(3f * u + 2f * v) * 0.2f;
				var transmission = (byte)Math.Clamp(
					value: (int)(155f + 100f * cloud),
					min: 55,
					max: 255
				);
				var index = (y * TextureSize + x) * 4;
				pixels[index] = transmission;
				pixels[index + 1] = transmission;
				pixels[index + 2] = transmission;
				pixels[index + 3] = 255;
			}
		}
		return pixels;
	}
}

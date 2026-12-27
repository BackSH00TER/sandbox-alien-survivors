using System;
using System.Collections.Generic;

/// <summary>Draws white, gooey blood shapes as RGBA pixels, ready to be tinted.</summary>
public static class BloodSplatShape
{
	private readonly record struct Blob(float X, float Y, float Radius);

	/// <summary>A central puddle with merged lobes and loose droplets around it.</summary>
	public static byte[] Splat(int size, int seed)
	{
		var random = new Random(seed);
		var blobs = new List<Blob> { new(X: 0f, Y: 0f, Radius: 0.2f) };
		for (var index = 0; index < 9; index++)
		{
			blobs.Add(RandomBlob(
				random: random,
				minDistance: 0.14f,
				maxDistance: 0.27f,
				minRadius: 0.035f,
				maxRadius: 0.08f
			));
		}

		for (var index = 0; index < 11; index++)
		{
			blobs.Add(RandomBlob(
				random: random,
				minDistance: 0.32f,
				maxDistance: 0.44f,
				minRadius: 0.01f,
				maxRadius: 0.03f
			));
		}

		return Draw(size: size, blobs: blobs);
	}

	public static byte[] Drop(int size)
	{
		var blobs = new List<Blob> { new(X: 0f, Y: 0f, Radius: 0.4f) };
		return Draw(size: size, blobs: blobs);
	}

	private static Blob RandomBlob(
		Random random,
		float minDistance,
		float maxDistance,
		float minRadius,
		float maxRadius
	)
	{
		var angle = random.NextSingle() * MathF.PI * 2f;
		var distance = minDistance + random.NextSingle() * (maxDistance - minDistance);
		var radius = minRadius + random.NextSingle() * (maxRadius - minRadius);
		return new Blob(
			X: MathF.Cos(angle) * distance,
			Y: MathF.Sin(angle) * distance,
			Radius: radius
		);
	}

	private static byte[] Draw(int size, List<Blob> blobs)
	{
		var pixels = new byte[size * size * 4];
		for (var y = 0; y < size; y++)
		{
			for (var x = 0; x < size; x++)
			{
				var u = (x + 0.5f) / size - 0.5f;
				var v = (y + 0.5f) / size - 0.5f;
				// Summed falloffs make nearby blobs flow into each other.
				var field = 0f;
				foreach (var blob in blobs)
				{
					var offsetX = u - blob.X;
					var offsetY = v - blob.Y;
					var ratio = blob.Radius * blob.Radius / (offsetX * offsetX + offsetY * offsetY + 0.000001f);
					field += ratio * ratio;
				}

				var coverage = Math.Clamp(
					value: (field - 0.85f) / 0.3f,
					min: 0f,
					max: 1f
				);
				var pixel = (y * size + x) * 4;
				pixels[pixel] = 255;
				pixels[pixel + 1] = 255;
				pixels[pixel + 2] = 255;
				pixels[pixel + 3] = (byte)(coverage * 255f);
			}
		}

		return pixels;
	}
}

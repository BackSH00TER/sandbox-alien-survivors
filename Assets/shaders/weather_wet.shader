import sbox.surface.v1;

[Translucent, Blend(BlendMode.Additive), NoDepthWrite, DepthBias(250, 0.5), ShaderFlag("translucent"),
	ShaderFlag("overlay"), ShaderFlag("NeedsLightProbe")]
public struct WeatherWet : ISurface
{
	[Attribute("SurfaceAmount")] float Wetness;
	[Attribute("SurfaceRegion")] float4 Region;
	[Attribute("SurfaceExposure")] Texture2D<float> Exposure;
	[Attribute("SurfacePuddles")] float Puddles;

	public void Evaluate(SurfaceInput i, inout SurfaceOutput o)
	{
		float2 uv = (i.Position.xy - Region.xy) / Region.z;
		clip(min(min(uv.x, uv.y), min(1.0 - uv.x, 1.0 - uv.y)));
		int2 pixel = min(int2(uv * Region.w), int2(Region.w - 1));
		float surfaceHeight = Exposure.Load(int3(pixel, 0));
		float exposed = 1.0 - smoothstep(20.0, 36.0, abs(i.Position.z - surfaceHeight));
		float upward = smoothstep(0.45, 0.85, normalize(i.Normal).z);
		float border = min(min(uv.x, uv.y), min(1.0 - uv.x, 1.0 - uv.y));
		float wetness = saturate(Wetness) * exposed * upward * smoothstep(0.0, 0.08, border);
		clip(wetness - 0.001);

		// Pooled water follows the receiving mesh, not a physics-traced plane below it.
		float2 p = i.Position.xy / 96.0;
		float pockets = sin(p.x + sin(p.y * 0.73)) * cos(p.y + sin(p.x * 0.61));
		pockets += sin(p.x * 2.13 + p.y * 1.37) * 0.18;
		float pooled = smoothstep(0.55, 0.85, pockets) * Puddles;
		pooled *= smoothstep(0.97, 0.995, normalize(i.Normal).z) * wetness;

		// Only reflected light is added; the original ground colour and texture stay intact.
		o.Albedo = 0;
		o.DiffuseScale = 0;
		o.Roughness = lerp(lerp(0.4, 0.28, wetness), 0.12, pooled);
		o.SpecularScale = lerp(0.35, 0.75, pooled);
		o.Metalness = 0;
		o.AmbientOcclusion = 1;
		o.Opacity = wetness * 0.22;
		o.Additive = true;
		o.ScreenReflections = false;
	}
}

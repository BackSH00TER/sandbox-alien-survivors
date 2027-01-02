import sbox.surface.v1;

[Translucent, Blend(BlendMode.Alpha), NoDepthWrite, DepthBias(250, 0.5), ShaderFlag("translucent"),
	ShaderFlag("overlay"), ShaderFlag("NeedsLightProbe")]
public struct WeatherWet : ISurface
{
	[Attribute("SurfaceAmount")] float Wetness;
	[Attribute("SurfaceRegion")] float4 Region;
	[Attribute("SurfaceExposure")] Texture2D<float> Exposure;

	public void Evaluate(SurfaceInput i, inout SurfaceOutput o)
	{
		float2 uv = (i.Position.xy - Region.xy) / Region.z;
		clip(min(min(uv.x, uv.y), min(1.0 - uv.x, 1.0 - uv.y)));
		int2 pixel = min(int2(uv * Region.w), int2(Region.w - 1));
		float surfaceHeight = Exposure.Load(int3(pixel, 0));
		float exposed = 1.0 - smoothstep(20.0, 36.0, abs(i.Position.z - surfaceHeight));
		float upward = smoothstep(0.45, 0.85, normalize(i.Normal).z);
		float wetness = saturate(Wetness) * exposed * upward;
		clip(wetness - 0.001);

		o.Albedo = float3(0.015, 0.02, 0.025);
		o.Roughness = lerp(0.4, 0.12, wetness);
		o.Metalness = 0;
		o.AmbientOcclusion = 1;
		o.Opacity = wetness * 0.3;
	}
}

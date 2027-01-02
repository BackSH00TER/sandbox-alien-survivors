#include "sbox/pass.slangh"

Mode( Forward );
#include "sbox/common_features.slangh"

#define S_TRANSLUCENT 1
#define BLEND_MODE_ALREADY_SET
#include "sbox/shared.slangh"

struct VertexInput
{
	#include "sbox/common_vertex_input.slangh"
};

struct PixelInput
{
	#include "sbox/common_pixel_input.slangh"
};

#if ( PROGRAM == VFX_PROGRAM_VS )
#include "sbox/vertex.slangh"

[shader( "vertex" )] PixelInput MainVs(VertexInput i)
{
	return FinalizeVertex(ProcessVertex(i));
}
#endif

#if ( PROGRAM == VFX_PROGRAM_PS )
#include "sbox/pixel.slangh"

RenderState(DepthWriteEnable, false);
RenderState(DepthFunc, GREATER_EQUAL);
RenderState(DepthBias, 250);
RenderState(SlopeScaleDepthBias, 0.5);
RenderState(BlendEnable, true);
RenderState(SrcBlend, SRC_ALPHA);
RenderState(DstBlend, INV_SRC_ALPHA);

float g_flSnowAmount < Attribute("SurfaceAmount"); Default(0); >;
float4 g_vSnowRegion < Attribute("SurfaceRegion"); >;
Texture2D<float> g_tSnowExposure < Attribute("SurfaceExposure"); SrgbRead(false); >;

float Hash(float2 p)
{
	uint2 q = uint2(int2(round(p))) * uint2(1597334673u, 3812015801u);
	uint n = (q.x ^ q.y) * 1597334673u;
	n ^= n >> 15;
	return float(n & 0xFFFFFFu) / 16777215.0;
}

float Noise(float2 p)
{
	float2 cell = floor(p);
	float2 f = frac(p);
	f = f * f * (3.0 - 2.0 * f);
	return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
		lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x), f.y);
}

[shader( "pixel" )] float4 MainPs(PixelInput i) : SV_Target0
{
	float3 world = i.vPositionWithOffsetWs.xyz + g_vHighPrecisionLightingOffsetWs.xyz;
	float2 uv = (world.xy - g_vSnowRegion.xy) / g_vSnowRegion.z;
	clip(min(min(uv.x, uv.y), min(1.0 - uv.x, 1.0 - uv.y)));
	int2 pixel = min(int2(uv * g_vSnowRegion.w), int2(g_vSnowRegion.w - 1));
	float surfaceHeight = g_tSnowExposure.Load(int3(pixel, 0));
	float exposed = 1.0 - smoothstep(20.0, 36.0, abs(world.z - surfaceHeight));
	float upward = smoothstep(0.45, 0.85, normalize(i.vNormalWs.xyz).z);
	float patches = Noise(world.xy * 0.025) * 0.7 + Noise(world.xy * 0.13) * 0.3;
	float coverage = smoothstep(patches - 0.08, patches + 0.08, g_flSnowAmount * 1.1);
	coverage *= exposed * upward * saturate(g_flSnowAmount * 8.0);
	clip(coverage - 0.001);

	Material m = Material::Init(i);
	float grain = Noise(world.xy * 0.12) * 0.7 + Noise(world.xy * 0.33) * 0.3;
	m.Albedo = lerp(float3(0.65, 0.72, 0.80), float3(0.96, 0.98, 1.0), grain);
	m.Roughness = 0.88;
	m.Metalness = 0;
	m.AmbientOcclusion = 1;
	m.Opacity = coverage * 0.95;
	return ShadingModelStandard::Shade(m);
}
#endif

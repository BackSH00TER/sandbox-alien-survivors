#include "sbox/pass.slangh"

Mode( Forward );
Mode( Depth, S_MODE_DEPTH );
#include "sbox/common_features.slangh"
#include "sbox/shared.slangh"
#include "sbox/view.slangh"
#include "sbox/instancing.slangh"

struct VertexInput
{
	float3 position : POSITION < Semantic(PosXyz); >;
	uint transform : TEXCOORD13 < Semantic(InstanceTransformUv); >;
};

struct PixelInput
{
	#include "sbox/common_pixel_input.slangh"
	float2 surface : TEXCOORD8;
};

#if ( PROGRAM == VFX_PROGRAM_VS )
[shader("vertex")] PixelInput MainVs(VertexInput input)
{
	PixelInput output = (PixelInput)0;
	float3x4 objectToWorld = GetTransformMatrix(input.transform);
	float3 world = mul(objectToWorld, float4(input.position, 1.0));
	output.vPositionPs = Position3WsToPs(world);
	output.vPositionWs = world;
	output.vNormalWs = float3(0, 0, 1);
	output.vVertexColor = float4(1, 1, 1, 1);
	output.surface = input.position.xy / 100.0;
	return output;
}
#endif

RenderState(DepthEnable, true);
RenderState(DepthWriteEnable, true);
RenderState(DepthFunc, GREATER_EQUAL);
RenderState(CullMode, NONE);

#if ( PROGRAM == VFX_PROGRAM_PS )
#include "sbox/pixel.slangh"

[shader("pixel")] float4 MainPs(PixelInput input) : SV_Target0
{
	float2 position = input.surface / float2(0.48, 0.35);
	float radius = length(position);
	float edge = 1.0 + sin(atan2(position.y, position.x) * 5.0) * 0.08;
	float mask = saturate((edge - radius) * 12.0);
	clip(mask - 0.01);
	Material material = Material::Init(input);
	material.Albedo = float3(0.025, 0.035, 0.045);
	material.Roughness = 0.18;
	material.Metalness = 0;
	material.AmbientOcclusion = 1;
	material.Opacity = 1;
	return ShadingModelStandard::Shade(material);
}
#endif

// tractor_beam: a standalone module, the whole shader for Borealis.Vulkan (docs/reference/borealis-standalone-modules.md).
// Additive light cone for mod_tractor_beam. UV.x tags the cone and core, with UV.y as height.
// The ground glow is a flat quad mapped to UV.x 2-3, because mesh simplification would drop a gradient stored on inner vertices.

#include "sbox/pass.slangh"

Mode( Forward );
#include "common/features.hlsl"

#define S_TRANSLUCENT 1
#define BLEND_MODE_ALREADY_SET
#include "common/shared.hlsl"

struct VertexInput
{
	#include "common/vertexinput.hlsl"
};

struct PixelInput
{
	#include "common/pixelinput.hlsl"
};

#if ( PROGRAM == VFX_PROGRAM_VS )
#include "common/vertex.hlsl"

[shader( "vertex" )] PixelInput MainVs( VertexInput i )
{
	return FinalizeVertex( ProcessVertex( i ) );
}

#endif // VS

#if ( PROGRAM == VFX_PROGRAM_PS )
#include "common/pixel.hlsl"

RenderState( DepthWriteEnable, false );
RenderState( CullMode, NONE );
RenderState( BlendEnable, true );
RenderState( SrcBlend, SRC_ALPHA );
RenderState( DstBlend, ONE );

float g_flBeamStrength < Attribute( "BeamStrength" ); Default( 1 ); >;
float3 g_vBeamColor < UiType( Color ); Default3( 0.05, 0.55, 1.0 ); UiGroup( "Beam,10/1" ); >;
float3 g_vCoreColor < UiType( Color ); Default3( 0.25, 0.95, 1.0 ); UiGroup( "Beam,10/2" ); >;

[shader( "pixel" )] float4 MainPs( PixelInput i ) : SV_Target0
{
	float part = i.vTextureCoords.x;
	// The model importer flips V.
	float along = saturate( 1.0 - i.vTextureCoords.y );
	float3 color;
	float alpha;

	if ( part > 1.5 )
	{
		along = length( i.vTextureCoords.xy - float2( 2.5, 0.5 ) ) * 2.0;
		// Landing disc: bright in the middle with a soft rim that melts into the ground.
		float inside = 1.0 - smoothstep( 0.45, 1.0, along );
		color = lerp( g_vCoreColor, g_vBeamColor, smoothstep( 0.0, 0.8, along ) );
		alpha = inside * lerp( 0.75, 0.35, along );
	}
	else
	{
		// Fading where the surface turns edge-on hides the cone's outline.
		float3 view = normalize( -i.vPositionWithOffsetWs.xyz );
		float facing = abs( dot( normalize( i.vNormalWs.xyz ), view ) );
		float topFade = 1.0 - smoothstep( 0.82, 1.0, along );
		float isCore = step( 0.3, part );
		float gradient = lerp( lerp( 0.14, 0.50, along ), 0.8 * along * along, isCore );
		color = lerp( g_vBeamColor, g_vCoreColor, isCore );
		alpha = gradient * topFade * pow( facing, 1.5 );
	}

	return float4( color, alpha * saturate( g_flBeamStrength ) );
}

#endif // PS

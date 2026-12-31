// suburbs_surface: a standalone module, the whole shader for Borealis.Vulkan (docs/reference/borealis-standalone-modules.md).
// Adds world-space grain and wear to the palette-textured suburb models, whose UVs only pick flat colors.
// Only use it on static objects: the pattern stays put when the object moves.

#include "sbox/pass.slangh"

Mode( Forward );
Mode( Depth );
#include "common/features.hlsl"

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

CreateInputTexture2D( TextureColor, Srgb, 8, "", "_color", "Material,10/10", Default3( 1.0, 1.0, 1.0 ) );
Texture2D g_tColor < Channel( RGB, Box( TextureColor ), Srgb ); SrgbRead( true ); OutputFormat( BC7 ); >;

// 0 samples the model's own UVs. Above 0 tiles the texture over the ground at this size, in units.
float g_flWorldTileSize < Default( 0 ); Range( 0, 1000 ); UiGroup( "Surface,10/5" ); >;
float g_flWearStrength < Default( 0.18 ); Range( 0, 1 ); UiGroup( "Surface,10/1" ); >;
float g_flWearSize < Default( 90 ); Range( 1, 500 ); UiGroup( "Surface,10/2" ); >;
float g_flGrainStrength < Default( 0.12 ); Range( 0, 1 ); UiGroup( "Surface,10/3" ); >;
float g_flGrainSize < Default( 3 ); Range( 0.5, 20 ); UiGroup( "Surface,10/4" ); >;

float Hash( float2 p )
{
	// Integer hash: neighboring cells must agree exactly on shared corners or seams appear.
	uint2 q = uint2( int2( round( p ) ) ) * uint2( 1597334673u, 3812015801u );
	uint n = ( q.x ^ q.y ) * 1597334673u;
	n ^= n >> 15;
	return float( n & 0xFFFFFFu ) / 16777215.0;
}

float Noise( float2 p )
{
	float2 cell = floor( p );
	float2 f = frac( p );
	f = f * f * ( 3.0 - 2.0 * f );
	return lerp( lerp( Hash( cell ), Hash( cell + float2( 1, 0 ) ), f.x ),
		lerp( Hash( cell + float2( 0, 1 ) ), Hash( cell + 1 ), f.x ), f.y );
}

// Flips every other tile so edges always meet, even when the texture itself does not tile cleanly.
float2 MirrorTile( float2 uv )
{
	return abs( frac( uv * 0.5 ) * 2.0 - 1.0 );
}

[shader( "pixel" )] float4 MainPs( PixelInput i ) : SV_Target0
{
	Material m = Material::Init( i );
	float3 position = i.vPositionWithOffsetWs.xyz + g_vCameraPositionWs.xyz;

	if ( g_flWorldTileSize > 0 )
	{
		// Blend two differently rotated and scaled copies by noise so the tiling does not read from above.
		float2 uv = position.xy / g_flWorldTileSize;
		float2 rotated = float2( uv.x * 0.61 - uv.y * 0.42, uv.x * 0.42 + uv.y * 0.61 );
		float3 first = g_tColor.Sample( g_sAniso, MirrorTile( uv ) ).rgb;
		float3 second = g_tColor.Sample( g_sAniso, MirrorTile( rotated ) ).rgb;
		m.Albedo = lerp( first, second, smoothstep( 0.3, 0.7, Noise( position.xy / 85.0 ) ) );
	}
	else
	{
		m.Albedo = g_tColor.Sample( g_sAniso, i.vTextureCoords.xy ).rgb;
	}

	float3 axis = abs( normalize( i.vNormalWs.xyz ) );
	float2 plane = axis.z > 0.6 ? position.xy : ( axis.x > axis.y ? position.yz : position.xz );

	float wear = Noise( plane / g_flWearSize ) * 0.6 + Noise( plane / ( g_flWearSize * 0.31 ) ) * 0.4 - 0.5;

	// Fade the grain out before it gets smaller than a pixel and shimmers.
	float2 grainPosition = plane / g_flGrainSize;
	float grainFade = saturate( 1.5 - length( fwidth( grainPosition ) ) );
	float grain = ( Noise( grainPosition ) - 0.5 ) * grainFade;

	m.Albedo *= max( 0.0, 1.0 + wear * 2.0 * g_flWearStrength + grain * 2.0 * g_flGrainStrength );
	m.Roughness = saturate( 0.85 + wear * 0.25 );
	m.Metalness = 0;
	m.AmbientOcclusion = 1;
	return ShadingModelStandard::Shade( m );
}

#endif // PS

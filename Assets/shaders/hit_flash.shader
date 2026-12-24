// hit_flash: a standalone module, the whole shader for Borealis.Vulkan (docs/reference/borealis-standalone-modules.md).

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

[shader( "pixel" )] float4 MainPs( PixelInput i ) : SV_Target0
{
	return float4( 1, 1, 1, 1 );
}

#endif // PS

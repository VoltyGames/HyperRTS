/** HyperRTS/Bark's URP Lit passes with windblown vertices. Include BarkInput.hlsl and URP's pass file first. */
#ifndef HYPERRTS_BARK_PASSES_INCLUDED
#define HYPERRTS_BARK_PASSES_INCLUDED

#define DISPLACED_LIT_INPUTS , float2 uv2 : TEXCOORD2, float2 uv3 : TEXCOORD3, float2 uv4 : TEXCOORD4, half4 color : COLOR
#define DisplaceLit(input, positionOS, normalOS) \
    positionOS = BarkWindPosition(positionOS, uv2, uv3, uv4, color, WindThisFrame());

#include "Packages/com.hyperrts.engine/Presentation/Rendering/ShaderLibrary/DisplacedURPPasses.hlsl"

#endif

/**
 * Adds the view fade to bark's colour and depth passes through the LODFadeCrossFade call they always make. Include
 * after BarkInput.hlsl and before the URP pass file, and not in the shadow caster.
 */
#ifndef HYPERRTS_BARK_VIEW_FADE_INCLUDED
#define HYPERRTS_BARK_VIEW_FADE_INCLUDED

#include "Packages/com.hyperrts.engine/Presentation/Environment/Vegetation/Shading/ViewFade.hlsl"

/** Applies the LOD cross fade, then the view fade. */
void BarkCrossFade(float4 positionCS)
{
    LODFadeCrossFade(positionCS);
    TreeViewFade(positionCS);
}
#define LODFadeCrossFade(positionCS) BarkCrossFade(positionCS)

#endif

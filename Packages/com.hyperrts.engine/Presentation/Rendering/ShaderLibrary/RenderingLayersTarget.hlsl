// URP's rendering layers output for a fragment: RENDERING_LAYERS_TARGET ends its parameter list, WRITE_RENDERING_LAYERS
// goes after its colour output and PASS_RENDERING_LAYERS hands the output on to a URP fragment. All are empty without
// _WRITE_RENDERING_LAYERS, which RenderingLayers.hlsl's pragmas set.
#ifndef HYPERRTS_RENDERING_LAYERS_TARGET_INCLUDED
#define HYPERRTS_RENDERING_LAYERS_TARGET_INCLUDED

#if defined(_WRITE_RENDERING_LAYERS)
    #define RENDERING_LAYERS_TARGET , out uint outRenderingLayers : SV_Target1
    #define WRITE_RENDERING_LAYERS outRenderingLayers = EncodeMeshRenderingLayer()
    #define PASS_RENDERING_LAYERS , outRenderingLayers
#else
    #define RENDERING_LAYERS_TARGET
    #define WRITE_RENDERING_LAYERS
    #define PASS_RENDERING_LAYERS
#endif

#endif

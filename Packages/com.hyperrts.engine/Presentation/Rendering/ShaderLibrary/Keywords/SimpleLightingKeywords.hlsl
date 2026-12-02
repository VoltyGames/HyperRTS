/**
 * URP lighting keywords for forward passes on the simple main-light shading of plants and flags: MainLightKeywords
 * plus screen space occlusion, irradiance, the Forward+ cluster loop and rendering layers.
 */
#include_with_pragmas "Packages/com.hyperrts.engine/Presentation/Rendering/ShaderLibrary/Keywords/MainLightKeywords.hlsl"
#pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
#pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE
#pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
#include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

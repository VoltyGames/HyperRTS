/** URP's passes with posed, built and deformed vertices. Include after the pass file. */
#ifndef HYPERRTS_LIT_TEAM_PASSES_INCLUDED
#define HYPERRTS_LIT_TEAM_PASSES_INCLUDED

#include "Packages/com.hyperrts.engine/Presentation/Rendering/LitTeam/LitTeamDeform.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Rendering/ShaderLibrary/RenderingLayersTarget.hlsl"

/**
 * Extra vertex inputs per pass. The forward pass reads UV1 as the lightmap UV, which animated meshes never use; other
 * passes take it apart.
 */
#if defined(UNIVERSAL_FORWARD_LIT_PASS_INCLUDED)
    #define DISPLACED_LIT_INPUTS BONE_INPUT BUILD_ORDER_INPUT
    #define LIT_TEAM_DEFORM_INDEX(input) input.staticLightmapUV
#else
    #define DISPLACED_LIT_INPUTS VAT_INDEX_INPUT BONE_INPUT BUILD_ORDER_INPUT
    #define LIT_TEAM_DEFORM_INDEX(input) vatIndex
#endif

/** Scrolls a track mesh's UV with its belt in every pass that samples a map; motion vectors write only positions. */
#if defined(UNIVERSAL_OBJECT_MOTION_VECTORS_INCLUDED)
    #define LIT_TEAM_SCROLL(input)
#else
    #define LIT_TEAM_SCROLL(input) SCROLL_TRACK_UV(input.texcoord)
#endif

/** Deforms the vertex in place, as DisplacedURPPasses expects. */
#define DisplaceLit(input, positionOS, normalOS) LIT_TEAM_DEFORM(LIT_TEAM_DEFORM_INDEX(input), positionOS, normalOS) LIT_TEAM_SCROLL(input)

#include "Packages/com.hyperrts.engine/Presentation/Rendering/ShaderLibrary/DisplacedURPPasses.hlsl"

#if defined(UNIVERSAL_FORWARD_LIT_PASS_INCLUDED)
/**
 * Forward vertex. Also hands the fragment the vertex as modelled, where detail maps and grime project from, so a weave
 * on a walking figure stays on its cloth instead of sliding over it.
 */
Varyings LitTeamForwardVertex(Attributes input DISPLACED_LIT_INPUTS, out float3 restOS : RESTPOSITION,
    out half3 restNormalOS : RESTNORMAL)
{
    UNITY_SETUP_INSTANCE_ID(input);
    restOS = input.positionOS.xyz;
    restNormalOS = half3(input.normalOS);
    DisplaceLit(input, input.positionOS.xyz, input.normalOS);
    return LitPassVertex(input);
}
#endif

/**
 * The fog fade's dither in the prepasses too, so SSAO and contact shadows thin out with the unit. Shadows stay
 * whole.
 */
#if defined(UNIVERSAL_DEPTH_ONLY_PASS_INCLUDED)
half LitTeamDepthOnlyFragment(Varyings input) : SV_TARGET
{
    UNITY_SETUP_INSTANCE_ID(input);
    ClipReveal(input.positionCS);
    return DepthOnlyFragment(input);
}
#elif defined(UNIVERSAL_FORWARD_LIT_DEPTH_NORMALS_PASS_INCLUDED)
void LitTeamDepthNormalsFragment(Varyings input, out half4 outNormalWS : SV_Target0 RENDERING_LAYERS_TARGET)
{
    UNITY_SETUP_INSTANCE_ID(input);
    ClipReveal(input.positionCS);
    DepthNormalsFragment(input, outNormalWS PASS_RENDERING_LAYERS);
}
#elif defined(UNIVERSAL_OBJECT_MOTION_VECTORS_INCLUDED)
/**
 * Motion vertex. URP takes last frame's position from the posed mesh, which reports the object's motion but not its
 * animation's, so the vertex is posed at last frame's clip time too.
 */
Varyings LitTeamMotionVertex(Attributes input DISPLACED_LIT_INPUTS)
{
    UNITY_SETUP_INSTANCE_ID(input);
    float3 last = input.position.xyz;
    float3 normalOS = float3(0.0, 1.0, 0.0);
    LIT_TEAM_DEFORM_AT(vatIndex, last, normalOS, _LastClipTime)
    LIT_TEAM_DEFORM(vatIndex, input.position.xyz, normalOS)
    Varyings output = vert(input);
    output.previousPositionCSNoJitter = mul(_PrevViewProjMatrix, mul(UNITY_PREV_MATRIX_M, float4(last, 1.0)));
    return output;
}

float4 LitTeamMotionFragment(Varyings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    ClipReveal(input.positionCS);
    return frag(input);
}
#endif

#endif

/** Ambient, sun, clustered-light and PBR setup shared by the custom lit shaders. Needs URP Lighting.hlsl first. */
#ifndef HYPERRTS_SCENE_LIGHTING_INCLUDED
#define HYPERRTS_SCENE_LIGHTING_INCLUDED

/** Surface Cache GI where it runs, else the ambient probe. */
half3 SurfaceCacheAmbient(float3 positionWS, half3 normalWS, half3 viewDirWS, float2 positionSS)
{
    GIParams giParams = (GIParams)0;
    giParams.positionWS = positionWS;
    giParams.normalWS = normalWS;
    giParams.viewDirWS = viewDirWS;
    giParams.positionSS = positionSS;
    URP_LIGHT_ACCUM3 ambient;
    half4 shadowMask;
    InitializeBakedGI(giParams, ambient, shadowMask);
    return ambient;
}

/** The InputData URP's light loop reads: LIGHT_LOOP_BEGIN looks for a variable named inputData. */
InputData LightLoopInput(float3 positionWS, float2 normalizedScreenSpaceUV)
{
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalizedScreenSpaceUV = normalizedScreenSpaceUV;
    return inputData;
}

/**
 * A ground pixel's lighting inputs, shared by terrain and roads so they light alike. The vertex SH feeds the
 * EVALUATE_SH_VERTEX and EVALUATE_SH_MIXED ambient modes.
 */
InputData GroundInputData(float3 positionWS, float4 positionCS, half3x3 tangentToWorld, half3 normalTS, half3 vertexSH)
{
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.positionCS = positionCS;
    inputData.tangentToWorld = tangentToWorld;
    const bool useNormalMap = true;
    inputData.normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, tangentToWorld), useNormalMap);
    inputData.geometricNormalWS = tangentToWorld[2];
    inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);

    // Per pixel, so the receiver normal bias applies and screen-space shadows resolve inside the call.
    const bool isSurfaceTypeTransparent = false;
    inputData.shadowCoord = TransformWorldToShadowCoord(positionWS, isSurfaceTypeTransparent,
        inputData.geometricNormalWS);

    GIParams giParams = (GIParams)0;
    giParams.vertexSH = vertexSH;
    giParams.positionWS = positionWS;
    giParams.normalWS = inputData.normalWS;
    giParams.viewDirWS = inputData.viewDirectionWS;
    giParams.positionSS = positionCS.xy;
    InitializeBakedGI(giParams, inputData.bakedGI, inputData.shadowMask);
    return inputData;
}

/**
 * The sun's shadow and cookie at a point, with no baked shadow mask. The normal pushes the shadow lookup off the
 * surface; billboards pass zero, having none.
 */
Light SunLight(float3 positionWS, float3 geometricNormalWS)
{
    const bool receiveShadows = true;
    const bool isSurfaceTypeTransparent = false;
    float4 shadowCoord = TransformWorldToShadowCoord(positionWS, isSurfaceTypeTransparent, geometricNormalWS);
    return GetMainLight(shadowCoord, positionWS, half4(1.0, 1.0, 1.0, 1.0), receiveShadows, isSurfaceTypeTransparent);
}

/**
 * URP's PBR for the opaque ground and its decals: metallic workflow, no clear coat, shadows and reflections on. Returns
 * pre-exposed colour, as URP Lit's forward pass writes it.
 */
URP_LIGHT_ACCUM4 GroundFragmentPBR(InputData inputData, SurfaceData surfaceData)
{
    const bool isSpecularSetup = false;
    const bool useSpecularHighlights = true;
    const bool useAlphaPremultiply = false;
    const bool useClearCoat = false;
    const bool receiveShadows = true;
    const bool isSurfaceTypeTransparent = false;
    const bool useEnvironmentReflections = true;
    URP_LIGHT_ACCUM4 color = UniversalFragmentPBR(inputData, surfaceData,
        isSpecularSetup,
        useSpecularHighlights,
        useAlphaPremultiply,
        useClearCoat,
        receiveShadows,
        isSurfaceTypeTransparent,
        useEnvironmentReflections);
    color.rgb = ClampExposed(GetPreExposureMultiplier() * color.rgb);
    return color;
}

#endif

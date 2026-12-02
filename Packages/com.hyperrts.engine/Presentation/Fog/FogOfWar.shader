/**
 * Fog of war over the opaques, rebuilding world position from depth so hills, trees and buildings fog where they
 * stand. Transparents apply FogOfWar.hlsl themselves.
 */
Shader "Hidden/HyperRTS/FogOfWar"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "FogOfWar"

            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.hyperrts.engine/Presentation/Fog/FogOfWar.hlsl"

            TEXTURE2D(_HyperRTSSightShape);
            SAMPLER(sampler_HyperRTSSightShape);
            /** The sight outline colour; a is 0 when no outline is shown. */
            half4 _HyperRTSSightShapeColor;

            /**
             * A thin line round the ground the selected units see, about a quarter of a cell wide. Its width is set on
             * the ground, not on screen, so crops and hedges don't break it into speckle.
             */
            half3 SightShapeOutline(half3 color, float3 positionWS)
            {
                float2 uv = (positionWS.xz - _HyperRTSFogOfWarRect.xy) / _HyperRTSFogOfWarRect.zw;
                half mask = SAMPLE_TEXTURE2D_LOD(_HyperRTSSightShape, sampler_HyperRTSSightShape, saturate(uv), 0).r;
                half edge = saturate(1.0 - abs(mask - 0.5) / 0.12) * _HyperRTSSightShapeColor.a;
                return lerp(color, _HyperRTSSightShapeColor.rgb, edge);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 color = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, input.texcoord, 0);
                float2 uv = input.positionCS.xy / _ScaledScreenParams.xy;
                float depth = SampleSceneDepth(uv);
                // The sky keeps its colour.
                if (depth <= 1e-6)
                {
                    return color;
                }

                float3 positionWS = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                half3 fogged = ApplyFogOfWar(color.rgb, FogOfWarAt(positionWS));
                if (_HyperRTSSightShapeColor.a > 0.0)
                {
                    fogged = SightShapeOutline(fogged, positionWS);
                }

                return half4(fogged, color.a);
            }
            ENDHLSL
        }
    }
}

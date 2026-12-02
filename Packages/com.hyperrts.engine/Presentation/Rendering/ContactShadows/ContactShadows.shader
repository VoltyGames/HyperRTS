/** URP's screen-space shadows, darkened where a short depth-buffer trace toward the sun hits something. */
Shader "Hidden/HyperRTS/ContactShadows"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ContactShadows"
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.hyperrts.engine/Presentation/Rendering/ShaderLibrary/Dither.hlsl"

            /** URP's screen-space shadow result, which this pass darkens. */
            TEXTURE2D(_ScreenSpaceShadowmapTexture);
            float4x4 _ContactShadowProjection;
            float4x4 _ContactShadowInverseProjection;
            /** View-space direction to the sun. */
            float3 _ContactShadowSun;
            /** Trace length in view-space metres, maximum steps, thickness in metres, and strength. */
            float4 _ContactShadowTrace;
            /** Screen width and height in pixels, and their reciprocals. */
            float4 _ContactShadowScreen;
            /** View depth the fade starts at, and one over its length. */
            float4 _ContactShadowFade;

            /** Metres that keep a surface from shadowing itself through depth precision at the start of the trace. */
            static const float SurfaceBias = 0.02;

            /** A trace shorter on screen takes fewer steps, since two samples in one pixel find nothing new. */
            static const float PixelsPerStep = 3.0;

            /** View-space position of a screen point at a raw depth. */
            float3 ViewPosition(float2 uv, float rawDepth)
            {
                float4 view = mul(_ContactShadowInverseProjection, float4(uv * 2.0 - 1.0, rawDepth, 1.0));
                return view.xyz / view.w;
            }

            /** Whether a raw depth is the far plane; depth is reversed. */
            bool IsSky(float rawDepth)
            {
                return rawDepth == 0.0;
            }

            /**
             * 1 where the first hit is at the start of the trace, fading to 0 at its far end. Clip space is linear
             * along the ray, so each step lerps it instead of projecting again.
             */
            half Occlusion(float3 start, float jitter)
            {
                float4 clipStart = mul(_ContactShadowProjection, float4(start, 1.0));
                float4 clipEnd = mul(_ContactShadowProjection, float4(start + _ContactShadowSun * _ContactShadowTrace.x, 1.0));
                float2 screenTrace = (clipEnd.xy / clipEnd.w - clipStart.xy / clipStart.w) * 0.5 * _ContactShadowScreen.xy;
                int steps = (int)clamp(ceil(length(screenTrace) / PixelsPerStep), 1.0, _ContactShadowTrace.y);
                [loop]
                for (int i = 0; i < steps; i++)
                {
                    float reach = (i + jitter) / steps;
                    float4 clip = lerp(clipStart, clipEnd, reach);
                    float2 uv = clip.xy / clip.w * 0.5 + 0.5;
                    if (any(uv != saturate(uv)))
                    {
                        return 0.0h;
                    }

                    float sceneDepth = LinearEyeDepth(LoadSceneDepth(uv * _ContactShadowScreen.xy), _ZBufferParams);
                    float behind = clip.w - sceneDepth;
                    if (behind > SurfaceBias && behind < _ContactShadowTrace.z)
                    {
                        return half(1.0 - reach * reach);
                    }
                }

                return 0.0h;
            }

            /** Darkens the screen-space shadow where the sun trace hits the depth buffer. */
            half Frag(Varyings input) : SV_Target
            {
                uint2 pixel = uint2(input.positionCS.xy);
                half shadow = LOAD_TEXTURE2D(_ScreenSpaceShadowmapTexture, pixel).x;
                float rawDepth = LoadSceneDepth(pixel);
                if (shadow <= 0.0h || IsSky(rawDepth))
                {
                    return shadow;
                }

                float3 start = ViewPosition(input.positionCS.xy * _ContactShadowScreen.zw, rawDepth);
                // View space looks down -z, so eye depth is -z.
                half fade = half(1.0 - saturate((-start.z - _ContactShadowFade.x) * _ContactShadowFade.y));
                if (fade <= 0.0h)
                {
                    return shadow;
                }

                // Grazing slopes hit or miss by the start offset alone; a moving one lets the upscaler average them.
                float jitter = TemporalDither(input.positionCS.xy);
                return shadow * (1.0h - half(_ContactShadowTrace.w) * fade * Occlusion(start, jitter));
            }
            ENDHLSL
        }
    }
}

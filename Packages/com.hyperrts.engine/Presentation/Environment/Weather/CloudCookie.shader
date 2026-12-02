/** Draws the cloud shadows and smoke columns into the sun's cookie; only CloudShadows uses it. */
Shader "Hidden/HyperRTS/CloudCookie"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        ZTest Always
        ZWrite Off
        Cull Off

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        /** The most smoke columns the cookie shades. */
        #define SMOKE_CAPACITY 32

        TEXTURE2D(_Clouds);
        /** Drift x and y, picture size and cookie area, in metres along the light's right and up. */
        float4 _CloudPlace;
        /** Camera x and y in light space, then texels per side. */
        float4 _CookieFocus;
        float4x4 _CookieWorldToLight;
        /** Each smoke column's foot in world space, then its radius. */
        float4 _HyperRTSSmokeStarts[SMOKE_CAPACITY];
        /** Each smoke column's top in world space, then its opacity. */
        float4 _HyperRTSSmokeEnds[SMOKE_CAPACITY];
        ENDHLSL

        Pass
        {
            Name "Clouds"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment CloudsFragment
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float CloudsFragment(Varyings input) : SV_Target
            {
                float area = _CloudPlace.w;
                float2 tile = (input.positionCS.xy / _CookieFocus.z - 0.5) * area;
                // The repeat of this texel nearest the camera, so the clouds stay seamless where the camera looks.
                float2 positionLS = tile + area * round((_CookieFocus.xy - tile) / area);
                float2 cloudUV = (positionLS - _CloudPlace.xy) / _CloudPlace.z + 0.5;
                return SAMPLE_TEXTURE2D_LOD(_Clouds, sampler_LinearRepeat, cloudUV, 0).r;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Smoke"

            Blend DstColor Zero

            HLSLPROGRAM
            #pragma vertex SmokeVertex
            #pragma fragment SmokeFragment

            struct SmokeVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 positionLS : TEXCOORD0;
                nointerpolation uint column : TEXCOORD1;
            };

            /** A world position's x and y on the light's right and up axes. */
            float2 LightSpace(float3 positionWS)
            {
                return mul(_CookieWorldToLight, float4(positionWS, 1.0)).xy;
            }

            /** Four copies per column, shifted a whole cookie inward, so a quad over the wrap edge draws both sides. */
            SmokeVaryings SmokeVertex(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
            {
                uint column = instanceID >> 2;
                float2 foot = LightSpace(_HyperRTSSmokeStarts[column].xyz);
                float2 top = LightSpace(_HyperRTSSmokeEnds[column].xyz);
                float reach = _HyperRTSSmokeStarts[column].w * 2.0;
                uint corner = vertexID % 6;
                float2 quad = float2(corner == 1 || corner == 2 || corner == 4 ? 1.0 : 0.0,
                    corner == 2 || corner == 4 || corner == 5 ? 1.0 : 0.0);

                SmokeVaryings output;
                output.positionLS = lerp(min(foot, top) - reach, max(foot, top) + reach, quad);
                output.column = column;
                float area = _CloudPlace.w;
                float2 footUV = frac(foot / area + 0.5);
                float2 copy = float2(instanceID & 1, (instanceID >> 1) & 1) * (1.0 - 2.0 * step(0.5, footUV));
                float2 uv = output.positionLS / area + 0.5 - floor(foot / area + 0.5) + copy;
                output.positionCS = float4(uv.x * 2.0 - 1.0, 1.0 - uv.y * 2.0, 0.5, 1.0);
                return output;
            }

            /** The column's foot-to-top segment seen from the sun, widening and thinning as it rises. */
            float SmokeFragment(SmokeVaryings input) : SV_Target
            {
                float2 foot = LightSpace(_HyperRTSSmokeStarts[input.column].xyz);
                float2 along = LightSpace(_HyperRTSSmokeEnds[input.column].xyz) - foot;
                float2 offset = input.positionLS - foot;
                float t = saturate(dot(offset, along) / max(dot(along, along), 1e-4));
                float radius = _HyperRTSSmokeStarts[input.column].w * (1.0 + t);
                float rim = 1.0 - smoothstep(0.0, radius, length(offset - along * t));
                float body = (0.6 + 0.4 * smoothstep(0.0, 0.3, t)) * (1.0 - 0.6 * t);
                return 1.0 - _HyperRTSSmokeEnds[input.column].w * body * rim;
            }
            ENDHLSL
        }
    }
}

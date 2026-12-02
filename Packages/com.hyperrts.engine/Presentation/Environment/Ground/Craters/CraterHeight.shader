/** Redraws a region of the terrain heightmap with building footprints levelled and craters dug out. */
Shader "Hidden/HyperRTS/CraterHeight"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        ZTest Always
        ZWrite Off
        Cull Off

        Pass
        {
            Name "CraterHeight"

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment CraterHeightFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Craters/CraterSink.hlsl"

            Texture2D<float> _OriginalHeights;
            /** First heightmap texel of the region in x and z. */
            float4 _HeightRegion;
            /** Terrain origin x and z, then metres per heightmap texel in x and z. */
            float4 _TerrainTexels;
            /** Heightmap units per metre. */
            float _DepthScale;
            /** World height of heightmap 0. */
            float _TerrainY;

            /** A footprint the ground is levelled to a height under, easing out over a skirt. */
            struct BuildingLevel
            {
                float2 center;
                /** Unit vector along the footprint's local x in world xz. */
                float2 right;
                /** Half extents of the footprint in metres. */
                float2 half;
                /** World height the ground is levelled to. */
                float target;
                float padding;
            };
            StructuredBuffer<BuildingLevel> _BuildingLevels;
            int _BuildingLevelCount;
            /** Metres over which the levelling eases out around a footprint. */
            float _LevelSkirt;

            /** How much of the level applies at positionXZ, 1 inside the footprint to 0 past the skirt. */
            float LevelWeight(BuildingLevel level, float2 positionXZ)
            {
                float2 offset = positionXZ - level.center;
                float2 forward = float2(-level.right.y, level.right.x);
                float2 local = float2(dot(offset, level.right), dot(offset, forward));
                return LevelSkirtWeight(local, level.half, _LevelSkirt);
            }

            // Pixel rows and heightmap rows both count from memory row 0, on every graphics API.
            float CraterHeightFragment(Varyings input) : SV_Target
            {
                int2 texel = (int2)_HeightRegion.xy + (int2)input.positionCS.xy;
                float2 positionXZ = _TerrainTexels.xy + texel * _TerrainTexels.zw;
                float original = _OriginalHeights.Load(int3(texel, 0));
                float levelled = original;
                for (int i = 0; i < _BuildingLevelCount; i++)
                {
                    BuildingLevel level = _BuildingLevels[i];
                    levelled = lerp(levelled, (level.target - _TerrainY) * _DepthScale, LevelWeight(level, positionXZ));
                }

                return max(levelled - CraterDepth(positionXZ) * _DepthScale, 0.0);
            }
            ENDHLSL
        }
    }
}

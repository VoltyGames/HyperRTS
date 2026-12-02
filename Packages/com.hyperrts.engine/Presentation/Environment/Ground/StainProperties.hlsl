/**
 * The _Stain* material fields GroundStains.hlsl reads. Include last inside the UnityPerMaterial CBUFFER so the terrain
 * and road shaders share one layout. Tiles are metres per texture repeat.
 */
float _StainRubbleTile;
half _StainRubbleSmoothness;
float _StainAshTile;
half _StainAshSmoothness;
half4 _StainCharColor;
float _StainMudTile;
half _StainMudSmoothness;
float _StainCraterTile;
half _StainCraterSmoothness;

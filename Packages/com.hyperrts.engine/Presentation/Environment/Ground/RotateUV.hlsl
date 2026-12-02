// Turning UVs by a (cos, sin) pair, shared by the hex cells, the terrain layers and the stains.
#ifndef HYPERRTS_ROTATE_UV_INCLUDED
#define HYPERRTS_ROTATE_UV_INCLUDED

// Turns uv clockwise by rotation, the turn's (cos, sin).
float2 RotateUV(float2 uv, float2 rotation)
{
    return float2(uv.x * rotation.x - uv.y * rotation.y, uv.x * rotation.y + uv.y * rotation.x);
}

#endif

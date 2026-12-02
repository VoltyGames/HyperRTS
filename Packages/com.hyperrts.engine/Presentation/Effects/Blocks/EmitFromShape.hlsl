/**
 * VFX Graph Initialize block: sets a particle's start offset and velocity in rig space. shape is 0 cone, 1 half ball,
 * 2 ground ring, 3 ball, 4 box; spread is the tilt in degrees; rim 1 starts on the edge; speed is the min and max in
 * metres a second. The shape's +Y is turned onto axis, and ground is stored in targetPosition.y as the bounce plane.
 */
void EmitFromShape(inout VFXAttributes attributes, in float3 origin, in float shape, in float radius, in float spread, in float2 speed, in float rim, in float3 axis, in float3 shapeScale, in float ground)
{
    float turn = VFXRAND * TWO_PI;
    float2 around = float2(cos(turn), sin(turn));
    float reach = lerp(sqrt(VFXRAND), 1.0, rim);
    float3 offset = float3(around.x, 0.0, around.y) * reach * radius;
    float3 direction = float3(around.x, 0.0, around.y);
    if (shape < 0.5 || shape > 3.5)
    {
        float tilt = radians(spread) * (radius > 0.0 && shape < 0.5 ? reach : VFXRAND);
        direction = float3(around.x * sin(tilt), cos(tilt), around.y * sin(tilt));
        if (shape > 3.5)
        {
            offset = (float3(VFXRAND, VFXRAND, VFXRAND) * 2.0 - 1.0) * radius;
        }
    }
    else if (shape < 1.5 || shape > 2.5)
    {
        float up = shape < 1.5 ? VFXRAND : VFXRAND * 2.0 - 1.0;
        float side = sqrt(1.0 - up * up);
        direction = float3(around.x * side, up, around.y * side);
        offset = direction * radius * pow(VFXRAND, 1.0 / 3.0);
    }

    // Rodrigues' turn of +Y onto the axis; straight down is a half turn about X.
    float3 normal = normalize(axis);
    float3x3 onto = float3x3(1.0, 0.0, 0.0, 0.0, -1.0, 0.0, 0.0, 0.0, -1.0);
    if (normal.y > -0.9999)
    {
        float3 k = float3(normal.z, 0.0, -normal.x);
        float3x3 across = float3x3(0.0, -k.z, k.y, k.z, 0.0, -k.x, -k.y, k.x, 0.0);
        float3x3 along = float3x3(k.x * k, k.y * k, k.z * k) / (1.0 + normal.y);
        onto = float3x3(normal.y, 0.0, 0.0, 0.0, normal.y, 0.0, 0.0, 0.0, normal.y) + across + along;
    }

    attributes.position = origin + mul(onto, offset * shapeScale);
    attributes.velocity = mul(onto, direction) * lerp(speed.x, speed.y, VFXRAND);
    attributes.targetPosition = float3(0.0, ground, 0.0);
}

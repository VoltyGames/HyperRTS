/**
 * VFX Graph Initialize block: moves a particle authored in rig space (+Y up, +Z forward, unscaled) to its Burst
 * event's pose. targetPosition becomes the ground plane's point: the origin raised by the scaled height EmitFromShape
 * left in its y.
 */
void PlaceAtBurst(inout VFXAttributes attributes, in float3 origin, in float3 normal, in float3 forward, in float3 scale)
{
    float3 up = normalize(normal);
    float3 right = normalize(cross(up, forward));
    float3 ahead = cross(right, up);
    float3 offset = attributes.position * scale.x;
    attributes.position = origin + offset.x * right + offset.y * up + offset.z * ahead;
    float3 velocity = attributes.velocity * scale.x;
    attributes.velocity = velocity.x * right + velocity.y * up + velocity.z * ahead;
    attributes.size *= scale.x;
    attributes.targetPosition = origin + float3(0.0, attributes.targetPosition.y * scale.x, 0.0);
}

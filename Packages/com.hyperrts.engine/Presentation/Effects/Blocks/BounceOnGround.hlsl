/**
 * VFX Graph Update block: bounces particles off the ground plane at targetPosition.y. bounce is the share of fall
 * speed kept, friction the share of ground speed lost.
 */
void BounceOnGround(inout VFXAttributes attributes, in float bounce, in float friction)
{
    float3 v = attributes.velocity;
    if (attributes.position.y < attributes.targetPosition.y && v.y < 0.0)
    {
        float keep = 1.0 - friction;
        attributes.position.y = attributes.targetPosition.y;
        attributes.velocity = float3(v.x * keep, -v.y * bounce, v.z * keep);
    }
}

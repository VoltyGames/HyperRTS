/**
 * VFX Graph Update block: takes drag metres a second off the speed until the particle stops, instead of drag in
 * proportion to speed. bySpeed 1 scales the drag by speed squared.
 */
void SlowDown(inout VFXAttributes attributes, in float drag, in float bySpeed, in float deltaTime)
{
    float speed = length(attributes.velocity);
    float slowing = drag * lerp(1.0, speed * speed, bySpeed) * deltaTime;
    attributes.velocity *= max(speed - slowing, 0.0) / max(speed, 0.0001);
}

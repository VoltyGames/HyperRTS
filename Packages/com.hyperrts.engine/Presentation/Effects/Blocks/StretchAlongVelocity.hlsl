/**
 * VFX Graph output block for quads oriented along velocity: stretches each to sizeLength times its size plus
 * speedLength metres per metre a second of speed. Turns the quad a quarter so spark sprites, which run along U, lie
 * along the velocity.
 */
void StretchAlongVelocity(inout VFXAttributes attributes, in float sizeLength, in float speedLength)
{
    float speed = sqrt(dot(attributes.velocity, attributes.velocity));
    attributes.angleZ = 90.0;
    attributes.scaleX = sizeLength + speed * speedLength / max(attributes.size, 0.0001);
}

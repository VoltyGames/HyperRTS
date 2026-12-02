/** VFX Graph Update block: moves particles at a constant world velocity that drag and bounces don't touch. */
void DriftAtVelocity(inout VFXAttributes attributes, in float3 drift, in float deltaTime)
{
    attributes.position += drift * deltaTime;
}

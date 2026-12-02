/** VFX Graph Update block: pushes particles downwind by the scene's wind, scaled by share. */
float4 _HyperRTSWindDirection;
float _HyperRTSWindStrength;

void DriftWithWind(inout VFXAttributes attributes, in float share, in float deltaTime)
{
    attributes.velocity += _HyperRTSWindDirection.xyz * (_HyperRTSWindStrength * share * deltaTime);
}

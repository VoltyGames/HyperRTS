/**
 * VFX Graph Update block: plays a flipbook of frames from a random start frame, span sheets per lifetime, wrapping,
 * so looping flames never start in step.
 */
void LoopFrames(inout VFXAttributes attributes, in float frames, in float span, in float deltaTime)
{
    attributes.texIndex = fmod(attributes.texIndex + span * frames * deltaTime / attributes.lifetime, frames);
}

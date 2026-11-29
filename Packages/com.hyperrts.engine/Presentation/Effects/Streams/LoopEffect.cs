using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace HyperRTS.Presentation.Effects.Streams;

/// <summary>A rig that streams while the entity is shown: exhaust, chimney smoke, a burning wreck.</summary>
[InternalBufferCapacity(0)]
public struct LoopEffect : IBufferElementData
{
    public UnityObjectRef<GameObject> Rig;

    /// <summary>Socket position in the entity's local space.</summary>
    public float3 Socket;

    /// <summary>Streams only while the health fraction is above this (a chimney stops once hit); 0 always.</summary>
    public float AboveHealth;

    /// <summary>Seconds it streams after the entity is first shown, then fades out; 0 forever.</summary>
    public float Duration;

    /// <summary>Most seconds the stream takes to fade out at the end of its <see cref="Duration"/>.</summary>
    private const float FadeSeconds = 2f;

    /// <summary>
    /// How strongly it streams at <paramref name="age"/> seconds: 1 until the last <see cref="FadeSeconds"/> (at most
    /// half the duration), then down to 0; 1 forever without a duration.
    /// </summary>
    public readonly float Strength(float age)
    {
        if (Duration <= 0f)
        {
            return 1f;
        }

        var fade = Mathf.Min(FadeSeconds, Duration * 0.5f);
        return Mathf.Clamp01((Duration - age) / fade);
    }
}

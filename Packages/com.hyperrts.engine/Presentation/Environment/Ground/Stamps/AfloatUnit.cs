using Unity.Entities;
using Unity.Mathematics;

namespace HyperRTS.Presentation.Environment.Ground.Stamps
{
    /// <summary>A seen unit standing in water, where it is and how wide a wake it leaves.</summary>
    public struct AfloatUnit
    {
        public Entity Entity;
        public float3 Position;
        public float Radius;
    }
}

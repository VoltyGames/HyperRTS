using Unity.Entities;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>What makes a squad figure show its other model.</summary>
public enum VariantReason : byte
{
    /// <summary>Its member fires the upgraded weapon.</summary>
    Upgraded,

    /// <summary>Its squad's weapon is set up and its member takes a crew place.</summary>
    Emplaced,
}

/// <summary>What a <see cref="SquadFigure"/> keeps for the model it shows: the entity, clips, baked height and muzzle.</summary>
public struct FigureModel
{
    public Entity Root;
    public BlobAssetReference<FigureClips> Clips;
    public float Height;

    /// <summary>Whether the model fires, so <see cref="MuzzleBone"/> is set.</summary>
    public bool HasMuzzle;

    /// <summary>The bone of the clips' table at the weapon's muzzle, its +Z along the barrel.</summary>
    public int MuzzleBone;
}

/// <summary>A figure model a squad figure can show instead of its own.</summary>
public struct FigureVariant
{
    /// <summary>Why the variant shows; the base model shows the rest of the time.</summary>
    public VariantReason Reason;
    public FigureModel Model;
}

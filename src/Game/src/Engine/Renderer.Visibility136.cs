using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Consumer contract; settings owner persists/applies these values.</summary>
public sealed record RenderVisibility136
{
    public float FogDensityMultiplier { get; init; } = 1;
    // Legacy persisted flag retained for save/settings compatibility. The terrain-only
    // frustum path is superseded: ground rejection cannot orphan visible tall objects.
    public bool ChunkCullingEnabled { get; init; }
    // Shared authored-board draw coverage for terrain, trees, scenery and track.
    // Zero bypasses coverage, preserving the full authored world draw.
    // See RenderCoverage87.SettingsLabel87/SettingsHelp87 for the UI contract.
    public float ChunkDistanceMetres { get; init; }
    public RenderVisibility136 Validate()
    {
        if(!float.IsFinite(FogDensityMultiplier)||FogDensityMultiplier<0||FogDensityMultiplier>2 ||
           !float.IsFinite(ChunkDistanceMetres)||ChunkDistanceMetres<0)
            throw new ArgumentOutOfRangeException(nameof(RenderVisibility136));
        return this;
    }
    public bool WithinDistance(Vector3 eye,Vector3 min,Vector3 max)
    {
        if(ChunkDistanceMetres==0)return true;
        // Point-to-AABB distance, not centre distance: never drop a chunk whose
        // nearest edge is within range (including a camera inside a board).
        var delta=Vector3.ComponentMax(Vector3.ComponentMax(min-eye,eye-max),Vector3.Zero);
        return (double)delta.X*delta.X+(double)delta.Y*delta.Y+(double)delta.Z*delta.Z <=
            (double)ChunkDistanceMetres*ChunkDistanceMetres;
    }
}

public sealed partial class Renderer
{
    public RenderVisibility136 Visibility136 { get; private set; } = new();
    public int TerrainChunksCulled136 { get; private set; }
    public void ApplyVisibility136(RenderVisibility136 settings)
    {
        Visibility136=settings.Validate();
        // Environment is already sampled/source-converted. Do not run the
        // physical weather conversion again or multiply repeatedly each frame.
        FogDensity=Environment.FogDensity*Visibility136.FogDensityMultiplier;
    }
}

using System;
using TrainzLab.Engine.Surveyor.SceneIntegration;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.TerrainIntegration;

/// <summary>Versioned CPUterrain/native-board/water publication. Root's actual
/// Scene consumes a COMPLETE snapshot on its owning GL thread; this class never
/// fabricates a GPU object or mutates root train-contact/physics suppliers.</summary>
public sealed partial class SurveyorTerrainScene
{
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly SurveyorTerrainSurface _surface;
    private SurveyorTerrainRenderGeometry? _rendered;
    private string? _renderedHash;
    private bool _requireRendered;
    public SurveyorTerrainSnapshot Current {get;private set;}
    public long Revision {get;private set;}
    public SurveyorTerrainScene(SurveyorTerrainSurface surface,SurveyorNativeGround initial)
    {_surface=surface;Current=surface.Build(initial);}
#if TRAINZLAB_SURVEYOR_90S1
    public SurveyorTerrainScene(SurveyorTerrainSurface actualOriginalSurface,SurveyorTerrainSnapshot actualPreparedInitial,string actualImportedGroundHash)
    {
        if(actualOriginalSurface.OriginalGndSha256!=actualPreparedInitial.OriginalGndSha256||actualPreparedInitial.CurrentGndSha256!=actualImportedGroundHash)throw new InvalidOperationException("Initial construction surface is from another original/current ground cohort.");
        _surface=actualOriginalSurface;Current=actualPreparedInitial;
    }
#endif
    private void Owner(){if(Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Terrain preview publication must run on its owning editor thread.");}
    public void RequireActualRenderedSurface(){Owner();_requireRendered=true;}
    public void AttachActualRenderedSurface(string originalGndHash,SurveyorTerrainRenderGeometry geometry)
    {
        Owner();
#if TRAINZLAB_SURVEYOR_90S1
        if(_requiredRenderKey21 is not null)throw new InvalidOperationException("Use the complete current-source terrain key, not GND-only attachment.");
#endif
        if(originalGndHash!=Current.CurrentGndSha256)throw new InvalidOperationException("Renderer packet is from a stale terrain generation.");_rendered=geometry;_renderedHash=originalGndHash;_requireRendered=true;
    }
    public SurveyorTerrainHit? Pick(SurveyorWorldRay ray)
    {
        Owner();
#if TRAINZLAB_SURVEYOR_90S1
        ValidateRenderedKey21();
#endif
        // build96: while a stroke is drawn the GPU copy is refreshed at most every ~0.1 s; pick the current CPU terrain meanwhile.
        if(_requireRendered){if(_rendered is null||_renderedHash!=Current.CurrentGndSha256)return SurveyorTerrainSurface.Pick(Current,ray);return _rendered.Pick(ray);}return SurveyorTerrainSurface.Pick(Current,ray);
    }
    internal SurveyorTerrainSnapshot PrepareMaterial18(SurveyorNativeGround current,TrainzLab.Engine.Surveyor.CoreOperations18.SurveyorGroundTextures18 owner){Owner();return _surface.BuildMaterial18(current,owner);}
    public SurveyorTerrainSnapshot Prepare(SurveyorNativeGround ground){Owner();return _surface.Build(ground);}
    public void Publish(SurveyorTerrainSnapshot snapshot,long expectedRevision)
    {Owner();if(expectedRevision!=Revision||snapshot.OriginalGndSha256!=Current.OriginalGndSha256)throw new InvalidOperationException("Stale/foreign terrain publication.");Current=snapshot;Revision++;}
}

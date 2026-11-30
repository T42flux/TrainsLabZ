#if TRAINZLAB_SURVEYOR_90S1
using System;
using OpenTK.Graphics.OpenGL4;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.CoreOperations18;
using TrainzLab.Engine.Surveyor.Native;
namespace TrainzLab.Engine.Surveyor.Backend21;

public sealed partial class SurveyorGroundPublication21 : IDisposable
{
    private readonly Scene _scene;private readonly SurveyorGroundTextures18 _resources;
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly Texture2DArray? _originalPalette,_originalWeights;private readonly int _originalLayers;
    private Texture2DArray? _palette,_weights;private bool _disposed;
    private string _groundHash98 = "";
    public string GndSha256 => _atlasRequiresRebuild98 ? "" : _groundHash98;
    private SurveyorNativeGround? _publishedGround98;
    public SurveyorGroundPublication21(Scene scene,SurveyorGroundTextures18 resources)
    {_scene=scene;_resources=resources;_originalPalette=scene.GroundArray;_originalWeights=scene.GroundWeights;_originalLayers=scene.GroundWeightLayers;}
    private void Context(){if(_disposed||Environment.CurrentManagedThreadId!=_thread||string.IsNullOrEmpty(GL.GetString(StringName.Version)))throw new InvalidOperationException("Actual owning ground material context required.");}
    public void Publish(SurveyorNativeGround actualGround,TerrainData actualTerrain)
    {
        Context();
        bool ownsArrays = ReferenceEquals(_scene.GroundArray,_palette) && ReferenceEquals(_scene.GroundWeights,_weights);
        if (!_atlasRequiresRebuild98 && ownsArrays && ReferenceEquals(_publishedGround98, actualGround)) return;
        string hash = actualGround.MaterialSourceHash98();
        if (GndSha256 == hash && ownsArrays) return;
        if (!_atlasRequiresRebuild98 && ownsArrays && _publishedGround98 is { } previous &&
            TryPublishPaintAtlas98(previous, actualGround, actualTerrain))
        {
            _publishedGround98 = actualGround;
            _groundHash98 = hash;
            return;
        }
        var data=_resources.Build(actualGround,actualTerrain);
        var layout = new Scene.SurveyorPaintAtlasLayout98(actualTerrain, data);
        using var staged=new SurveyorOwnedResources21();
        try
        {
            var stage=staged.Own(_scene.PrepareSurveyorGroundArrays18(data,actualTerrain));
            if(_groundHash98.Length>0&&(!ReferenceEquals(_scene.GroundArray,_palette)||!ReferenceEquals(_scene.GroundWeights,_weights)))throw new InvalidOperationException("Ground material namespace changed before commit.");
            _=stage.Commit();var oldPalette=_palette;var oldWeights=_weights;_palette=_scene.GroundArray;_weights=_scene.GroundWeights;
            _atlasLayout98 = layout;
            _atlasRequiresRebuild98 = false;
            _groundHash98 = hash;
            _publishedGround98 = actualGround;
            // The stage relinquished its actual arrays in Commit; its Dispose is
            // now empty. Old arrays retire independently even if one Delete fails.
            staged.Dispose();using var retired=new SurveyorOwnedResources21();if(oldPalette is not null)retired.Own(oldPalette);if(oldWeights is not null)retired.Own(oldWeights);
        }
        catch(Exception error){staged.Abort(error);throw;}
    }
    public void Dispose()
    {
        if(_disposed)return;Context();
        try
        {
            if(_groundHash98.Length>0&&(!ReferenceEquals(_scene.GroundArray,_palette)||!ReferenceEquals(_scene.GroundWeights,_weights)))throw new InvalidOperationException("Ground ownership changed before retirement.");
            _scene.RestoreSurveyorGroundArrays18(_originalPalette,_originalWeights,_originalLayers);
            using var retired=new SurveyorOwnedResources21();if(_palette is not null)retired.Own(_palette);if(_weights is not null)retired.Own(_weights);_palette=null;_weights=null;
        }
        finally{_disposed=true;}
    }
}
#endif

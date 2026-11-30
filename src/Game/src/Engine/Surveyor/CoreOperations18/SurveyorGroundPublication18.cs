#if TRAINZLAB_SURVEYOR_90S1
using System;
using OpenTK.Graphics.OpenGL4;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.CoreOperations18;

public sealed class SurveyorGroundPublication18 : IDisposable
{
    private readonly Scene _scene;private readonly SurveyorGroundTextures18 _resources;
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly Texture2DArray? _originalPalette,_originalWeights;private readonly int _originalLayers;
    private Texture2DArray? _palette,_weights;private bool _disposed;
    public string GndSha256 {get;private set;}="";
    public SurveyorGroundPublication18(Scene actualScene,SurveyorGroundTextures18 actualResources)
    {_scene=actualScene;_resources=actualResources;_originalPalette=actualScene.GroundArray;_originalWeights=actualScene.GroundWeights;_originalLayers=actualScene.GroundWeightLayers;}
    private void Context(){if(_disposed||Environment.CurrentManagedThreadId!=_thread||string.IsNullOrEmpty(GL.GetString(StringName.Version)))throw new InvalidOperationException("Actual owning editor GL context required for ground materials.");}
    public void Publish(SurveyorNativeGround actualGround,TerrainData actualTerrain)
    {
        Context();string hash=NativeBytes.Hash(actualGround.Encode());if(GndSha256==hash&&ReferenceEquals(_scene.GroundArray,_palette)&&ReferenceEquals(_scene.GroundWeights,_weights))return;
        var data=_resources.Build(actualGround,actualTerrain);using var stage=_scene.PrepareSurveyorGroundArrays18(data,actualTerrain);
        if(GndSha256.Length>0&&(!ReferenceEquals(_scene.GroundArray,_palette)||!ReferenceEquals(_scene.GroundWeights,_weights)))throw new InvalidOperationException("Another owner replaced current ground material arrays.");
        _=stage.Commit();var retiredPalette=_palette;var retiredWeights=_weights;_palette=_scene.GroundArray;_weights=_scene.GroundWeights;GndSha256=hash;
        retiredPalette?.Dispose();retiredWeights?.Dispose();
    }
    public void Dispose()
    {
        Context();if(GndSha256.Length>0&&(!ReferenceEquals(_scene.GroundArray,_palette)||!ReferenceEquals(_scene.GroundWeights,_weights)))throw new InvalidOperationException("Ground material ownership changed before retirement.");
        _scene.RestoreSurveyorGroundArrays18(_originalPalette,_originalWeights,_originalLayers);_palette?.Dispose();_weights?.Dispose();_palette=null;_weights=null;_disposed=true;
    }
}
#endif

#if TRAINZLAB_SURVEYOR_90S1
using System;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class ScenerySoundSystem
{
    private ScenerySoundEnvironment27? _editorEnvironment27;
    public static ScenerySoundSystem LoadEditor27(SceneAssets actualAssets,AudioEngine actualAudio,ScenerySoundEnvironment27 actualApplicationEnvironment,string? actualSoundAssetsRoot27=null)
    {
        ArgumentNullException.ThrowIfNull(actualApplicationEnvironment);
        var owner=LoadEnvironment27(actualAssets,actualAudio,actualApplicationEnvironment.Random,actualSoundAssetsRoot27);
        owner._editorEnvironment27=actualApplicationEnvironment;return owner;
    }
    public void TickEditor27(double actualEnvironmentHours,Vector3 actualListener)
    {
        if(_editorOwnerRetired26)throw new ObjectDisposedException(nameof(ScenerySoundSystem));
        var environment=_editorEnvironment27??throw new InvalidOperationException("This is not an adopted editor environment sound owner.");
        if(!ReferenceEquals(_soundRandom27.Identity,environment.Random.Identity))throw new InvalidOperationException("Foreign editor sound environment stream.");
        Tick(environment.Clock,actualEnvironmentHours,actualListener);
    }
}
#endif

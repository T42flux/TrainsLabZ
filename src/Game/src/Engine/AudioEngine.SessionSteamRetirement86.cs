namespace TrainzLab.Engine;

public sealed partial class AudioEngine
{
    /// <summary>Retire ONLY this real session's voices. Detached candidates and
    /// old/new worlds can share native numbers, never TrainVehicle references.</summary>
    internal void ReleaseSessionSteamSafetyVoices86(TrainSim world)
    {
        foreach(var voice in _steamSafetyVoices.Where(v=>v.IsOwnedBy86(world)).ToArray())voice.Release();
    }
}

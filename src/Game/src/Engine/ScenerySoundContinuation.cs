namespace TrainzLab.Engine;

/// <summary>Desktop continuation for original SoundScript owners. Source group
/// arithmetic is native; saving physical playback is an explicit PC adaptation.</summary>
public sealed class ScenerySoundContinuation
{
    public int Version {get;set;}=1;
    public string CatalogSha256 {get;set;}="";
    public float Clock {get;set;}
    public double NextAdmission {get;set;}
    public List<SceneryOwnerContinuation> Owners {get;set;}=[];
    public List<string> Admitted {get;set;}=[];
    public Dictionary<string,string> Events {get;set;}=new(StringComparer.Ordinal);
    public List<SceneryVoiceContinuation> Voices {get;set;}=[];
}
public sealed class SceneryOwnerContinuation
{
    public string Key {get;set;}="";
    public string Kuid {get;set;}="";
    public float[] Position {get;set;}=[];
    public int Generation {get;set;}
    public float Value {get;set;}
    public NativeSoundScriptOwner.SavedGroup[] Groups {get;set;}=[];
}
public sealed record SceneryVoiceContinuation(string Tag,string Owner,string Group,string Sample,
    AudioEngine.SoundScriptPlayback Playback);

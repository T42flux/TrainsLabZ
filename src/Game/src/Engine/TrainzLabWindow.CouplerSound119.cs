namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    internal const string NativeCouplerErrorId119="original-ui:sounds/error2.wav";
    internal const string NativeCouplerErrorPath119="ui/error2.wav";
    internal const string NativeCouplerErrorSha119="15e82ec55699bc593d784c0bdc72f24dcc9ca32a2f5de35840c9db0bb4c67896";
    internal string LastNativeCouplerUiDetail119="";
    /// <summary>Original5545c8 -> WorldState42ad10 plays sounds/error2.wav
    /// once without a position. Hidden/stale receivers do not call this.</summary>
    private bool PlayNativeCouplerRefusal119()
    {
        if(_audio is not{Enabled:true}audio||
            !audio.RegisterOriginalSample(NativeCouplerErrorId119,NativeCouplerErrorPath119,NativeCouplerErrorSha119))return false;
        return audio.Play(NativeCouplerErrorId119,position:null,gainScale:1,loop:false,
            voiceClass:AudioEngine.VoiceClass.Event,absoluteGain:true);
    }
}

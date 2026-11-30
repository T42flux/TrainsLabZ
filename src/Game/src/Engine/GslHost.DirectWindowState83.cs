namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    public void PublishDirectMiscTools83(SourceMiscToolsState83 state)
    {
        if(!IsInProcess83||!state.Managed||state.Context.Length!=32||state.EffectAck>state.EffectSequence)
            throw new InvalidDataException("Invalid direct tools owner publication.");
        MiscTools83State=state;miscTools83Context=state.Context;MiscTools83Applied=state.EffectAck;
    }
    public void DeliverDirectWindowPosted83(string major,string minor)
    {
        var graph=NativeServiceWorld?.SourceTrackGraph??throw new InvalidOperationException("No direct UI world identity.");
        var router=NativePostedRouter??throw new InvalidOperationException("No direct shared message owner.");
        if(!router.Post(graph.WorldIdentity,0,major,minor))throw new InvalidOperationException("Direct UI message was refused.");
    }
}

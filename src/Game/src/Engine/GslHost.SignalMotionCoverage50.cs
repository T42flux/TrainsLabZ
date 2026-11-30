using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private readonly Dictionary<int,NativeSignalMotionCoverage50.Submission> signalMotionFrames50=[];
    private string WithSignalMotionCoverage50(string frame,int request,IGslStateSource source,
        IReadOnlyList<GslTrainFeed> feeds,long fence)
    {
        if(!NativeSignalMotionCoverage50.Enabled||NativeServiceWorld is not{}world)return frame;
        try
        {
            using var parsed=JsonDocument.Parse(frame);var root=parsed.RootElement;
            if(!root.TryGetProperty("signal_query_publications83",out var journal)||
                !root.TryGetProperty("native_track_graph",out var graph)||graph.ValueKind!=JsonValueKind.Object)
                return frame;
            var envelope=JsonSerializer.Deserialize<NativeSignalQueryPublications83.Envelope>(journal.GetRawText(),NativeSignalJson)
                ??throw new InvalidDataException("Missing actual frame journal envelope");
            if(world.SignalQueryPublications83 is not{}owner||owner.Sequence!=envelope.Sequence||owner.Acknowledged!=envelope.Acknowledged)
                throw new InvalidDataException("Frame journal changed during capture");
            using var absent=JsonDocument.Parse("null");
            var turntables=root.TryGetProperty("turntables",out var tables)?tables:absent.RootElement;
            var submitted=world.CaptureSignalMotionCoverage50(this,_proc,_stdin,source,request,fence,feeds,
                root.GetProperty("trains"),root.GetProperty("junctions"),turntables,graph,envelope);
            if(submitted is null)return frame;
            if(signalMotionFrames50.Count>=256){world.RefuseSignalMotionCoverage50("host frame submission bound exceeded");signalMotionFrames50.Clear();return frame;}
            signalMotionFrames50.Add(request,submitted);
            // Exact twins of the tokens ALREADY emitted by this one BuildFrame.
            // No source getter, graph capture or journal capture is replayed.
            return frame[..^1]+",\"signal_motion_proof83\":"+JsonSerializer.Serialize(submitted.Proof,NativeSignalJson)+"}";
        }
        catch(Exception){world.RefuseSignalMotionCoverage50("frame envelope observer failed");return frame;}
    }
    private void AcknowledgeSignalMotionFrame50(int request)
    {
        if(!signalMotionFrames50.Remove(request,out var submitted))return;
        try{submitted.Owner.Acknowledge(submitted);}
        catch(Exception){NativeServiceWorld?.RefuseSignalMotionCoverage50("motion frame acknowledgement observer failed");}
    }
    private void ResetSignalMotionFrames50(string reason)
    {
        signalMotionFrames50.Clear();NativeServiceWorld?.RefuseSignalMotionCoverage50(reason);
    }
}

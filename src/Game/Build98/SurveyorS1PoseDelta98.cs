#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.ManagedS1;

public sealed partial class SurveyorS1SceneData
{
    internal sealed record PlainPoseDelta98(long PreviousGeneration, SurveyorS1Instance[] Previous,
        SurveyorS1Instance[] Current);
    internal PlainPoseDelta98? PlainPose98 { get; private init; }
    private Dictionary<uint,(int Start,int Count)>? _actorParts98;

    private Dictionary<uint,(int Start,int Count)> IndexActorParts98()
    {
        var ranges=new Dictionary<uint,(int Start,int Count)>();
        for (int start=0,end; start<Instances.Count; start=end)
        {
            uint actor=Instances[start].ActorId;
            end=start+1;
            while (end<Instances.Count && Instances[end].ActorId==actor) end++;
            ranges.Add(actor,(start,end-start));
        }
        return ranges;
    }

    internal SurveyorS1SceneData? TryWithPlainPose98(byte[] bytes, SurveyorNativeRecord record,
        SurveyorS1Catalog catalog, bool routeBank)
    {
        var ranges=_actorParts98 ??= IndexActorParts98();
        if (!ranges.TryGetValue(record.Id,out var range)) return null;
        var current=new List<SurveyorS1Instance>(range.Count);
        AppendWideActor98(bytes,record,catalog,routeBank,current,new());
        if (current.Count!=range.Count) return null;
        var before=new SurveyorS1Instance[range.Count];
        for (int i=0;i<current.Count;i++)
        {
            var old=Instances[range.Start+i];
            var next=current[i];
            if (old.ActorId!=next.ActorId || old.Resource!=next.Resource || old.MeshId!=next.MeshId ||
                !ReferenceEquals(old.Geometry,next.Geometry) || old.Night!=next.Night || old.Layer!=next.Layer ||
                old.Animation97f11 is not null || next.Animation97f11 is not null)
                return null;
            before[i]=old;
        }

        var rows=new List<SurveyorS1Instance>(Instances);
        for (int i=0;i<current.Count;i++) rows[range.Start+i]=current[i];
        return new(checked(Generation+1),rows)
        {
            _actorParts98=ranges,
            PlainPose98=new(Generation,before,current.ToArray())
        };
    }
}
#endif

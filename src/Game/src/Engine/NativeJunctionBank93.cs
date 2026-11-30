using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed record NativeJunctionActor93(bool Session,uint Id,int IdWordOffset,int TagOffset,string RecordSha256,SurveyorNativeKuid Asset,SurveyorNativeCoordinate Position,uint YawBits,byte Layer,uint Handle,uint DistanceBits,bool Forward,bool Original)
{
    public bool HasPrimaryWindow {get;init;}
    public uint InnerRangeBits {get;init;}
    public uint OuterRangeBits {get;init;}
    public byte Policy {get;init;}
    public byte SecondaryPolicy {get;init;}
}

public sealed class NativeJunctionBank93
{
    public IReadOnlyList<NativeJunctionActor93> Actors {get;}
    public IReadOnlyList<uint> Added {get;}
    public IReadOnlyList<uint> Retired {get;}
    internal static IEnumerable<NativeObsActor93> OwnershipOrder98(NativeObsPopulation93 population)
        => population.Actors.Values.Where(actor=>actor.Tag==SurveyorManualJunctionWire98.Tag)
            .OrderBy(actor=>population.TryOriginalLayerMergeActor98(actor,out _) ? 0 : actor.HasPrimaryWindow ? 1 : 2);
    public NativeJunctionBank93(byte[] original,byte[] current,bool session)
    {
        string member=session?"session/profile.obs":"route/mapfile.obs";var old=NativeObsPopulation93.ReadBank93(member,original).ToDictionary(a=>a.Key.Id);var next=NativeObsPopulation93.ReadBank93(member,current);var actors=new List<NativeJunctionActor93>();
        foreach(var actor in next.Where(a=>a.Tag==0x6a6e4f62))
        {
            var wire=SurveyorJunctionWire25.Read(actor.Record.Capture());bool existing=old.TryGetValue(actor.Key.Id,out var before);
            if(existing&&(before!.Resource!=actor.Resource||before.Tag!=actor.Tag))throw new InvalidDataException("Surviving native junction changed its real resource/class.");
            if(!existing && !SurveyorManualJunctionWire98.IsManual(wire,session))
            {
                var p=wire.MapObjectPrefix;
                float distance = BitConverter.UInt32BitsToSingle(wire.DistanceBits);
                if(actor.Key.Id>=1000000||actor.Resource!=new SurveyorNativeKuid(100553,uint.MaxValue)||p.Length!=44||NativeDomainBytes93.U(p,0)!=4||NativeDomainBytes93.U(p,4)!=0xff000000||p[8]!=0||p[9]!=1||NativeDomainBytes93.U(p,30)!=0||NativeDomainBytes93.U(p,34)!=0||NativeDomainBytes93.U(p,39)!=1||p[43]!=0||!wire.HasPrimaryWindow||wire.InnerRangeBits!=0||wire.OuterRangeBits!=0x41a00000||wire.Policy!=0||wire.SecondaryPolicy!=0||
                    (wire.DistanceBits!=0&&(!float.IsFinite(distance)||distance<=0))||wire.Handle==uint.MaxValue||actor.Position.X<0||actor.Position.X>=720||actor.Position.Y<0||actor.Position.Y>=720)throw new InvalidDataException("Added bOnj differs from the actual default-region MapObject4/Actor1/Trackside2 constructor.");
            }
            actors.Add(new(session,actor.Key.Id,actor.IdOffset,actor.IdOffset+4,actor.RecordSha256,actor.Resource,actor.Position,actor.YawBits,actor.Layer,wire.Handle,wire.DistanceBits,wire.Forward,existing){HasPrimaryWindow=wire.HasPrimaryWindow,InnerRangeBits=wire.InnerRangeBits,OuterRangeBits=wire.OuterRangeBits,Policy=wire.Policy,SecondaryPolicy=wire.SecondaryPolicy});
        }
        Actors=actors.AsReadOnly();Added=actors.Where(a=>!a.Original).Select(a=>a.Id).ToArray();Retired=old.Values.Where(a=>a.Tag==0x6a6e4f62&&!next.Any(n=>n.Key.Id==a.Key.Id)).Select(a=>a.Key.Id).ToArray();
    }
}

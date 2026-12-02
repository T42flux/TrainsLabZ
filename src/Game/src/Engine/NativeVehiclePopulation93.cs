using System.Text;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.Backend20;

namespace TrainzLab.Engine;

public sealed record NativeVehicleSource93(string Member,uint TrainId,int Ordinal,SurveyorNativeKuid Resource,bool Reversed,string Name,int BodyOffset,int BodyLength,int CoordinateOffset,SurveyorNativeCoordinate Position,uint YawBits,byte Layer,NativeTrackCoordinate Coordinate,bool Legacy,bool FrontConnected,bool RearConnected,string BodySha256,NativeDomainFrame93 Body);
public sealed record NativeTrainSource93(NativeDomainKey93 Key,int RecordOffset,uint Version,NativeTrackCoordinate? Head,IReadOnlyList<NativeVehicleSource93> Vehicles,string RecordSha256,NativeDomainFrame93 Record);

/// <summary>Both real train banks: route TRC and the bounded third profile DAT
/// block. Vehicles retain their actual framed body/resource/order and source
/// offsets. Train IDs/ordinals are NOT allocated runtime object identities.</summary>
public sealed class NativeVehiclePopulation93
{
    public IReadOnlyList<NativeTrainSource93> Trains {get;}
    public IReadOnlyList<NativeVehicleSource93> Vehicles {get;}
    public string SourceSha256 {get;}
    public NativeVehiclePopulation93(IReadOnlyDictionary<string,byte[]> current) : this(current, false) { }
    internal const string LocalSessionMember98 = "port/classic-session-train-controls";
    internal NativeVehiclePopulation93(IReadOnlyDictionary<string,byte[]> current,bool routeOnly98,byte[]? localSessionTrains98=null)
    {
        if (localSessionTrains98 is not null && !routeOnly98)
            throw new InvalidDataException("Local TrainControls require a map-only source.");
        if (routeOnly98 && current.ContainsKey("session/profile.dat"))
            throw new InvalidDataException("A map-only source cannot own a session train population.");
        var trains=new List<NativeTrainSource93>();byte[] route=current["route/mapfile.trc"],profile=routeOnly98
            ? localSessionTrains98 ?? Array.Empty<byte>() : current["session/profile.dat"];
        Decode("route/mapfile.trc",route,0,route.Length,new SurveyorTrainLayers20(route).Members,trains);
        if (!routeOnly98)
        {
            var profileOwner=new SurveyorProfileTrains20(profile);profileOwner.RequireRetirementAuthority();
            var blocks=ProfileBlocks(profile);var trainBlock=blocks[2];
            if (trainBlock.Length != 0)
                Decode("session/profile.dat",profile,trainBlock.Offset,trainBlock.Length,profileOwner.Members,trains);
        }
        else if (profile.Length != 0)
            Decode(LocalSessionMember98,profile,0,profile.Length,new SurveyorTrainLayers20(profile,profileBlock:true).Members,trains);
        Trains=trains.AsReadOnly();Vehicles=System.Array.AsReadOnly(trains.SelectMany(t=>t.Vehicles).ToArray());
        SourceSha256=NativeDomainBytes93.Hash(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new{route=NativeDomainBytes93.Hash(route),profile=NativeDomainBytes93.Hash(profile),members=Vehicles.Select(v=>new{v.Member,v.TrainId,v.Ordinal,v.BodySha256})}));
    }
    public static IReadOnlyList<(int Offset,int Length)> ProfileBlocks(byte[] profile)
    {
        if(NativeDomainBytes93.U(profile,0)!=3)throw new NotSupportedException("Native edited profile needs the actual profile3 envelope.");
        var result=new List<(int,int)>();int p=4;
        for(int i=0;i<3;i++){int length=NativeDomainBytes93.Extent(profile,p);p=checked(p+4);if(p>profile.Length-length)throw new InvalidDataException("Profile block exceeds its owning DAT extent.");result.Add((p,length));p=checked(p+length);}
        return result;
    }
    private static void Decode(string member,byte[] bytes,int offset,int length,IReadOnlyList<SurveyorTrainLayers20.Member> members,List<NativeTrainSource93> result)
    {
        byte[] block=bytes.AsSpan(offset,length).ToArray();var container=new SurveyorNativeRecords(block);if(container.EndOffset!=block.Length)throw new InvalidDataException("Unconsumed train-bank suffix.");
        foreach(var row in container.Records)
        {
            int start=offset+row.PayloadOffset,end=start+row.PayloadLength;
            uint version=NativeDomainBytes93.U(bytes,start+4);int count=NativeDomainBytes93.Extent(bytes,start+8,1000000);
            if(row.Tag!=0x74724374||NativeDomainBytes93.U(bytes,start)!=0xcaffa1da||version is not(7 or 9))throw new InvalidDataException("Current native TrainControls header changed class/version.");
            NativeTrackCoordinate? head=null;
            if(count>0)
            {
                if(start>end-28||NativeDomainBytes93.U(bytes,start+12)!=0||NativeDomainBytes93.U(bytes,start+24)>1)throw new InvalidDataException("Invalid nonempty native TrainControls head coordinate.");
                head=new(checked((int)NativeDomainBytes93.U(bytes,start+16)),BitConverter.UInt32BitsToSingle(NativeDomainBytes93.U(bytes,start+20)),NativeDomainBytes93.U(bytes,start+24)!=0);
            }
            var cars=new List<NativeVehicleSource93>();int prefix=start+28;
            foreach(var frame in members.Where(m=>m.TrainId==row.Id).OrderBy(m=>m.Ordinal))
            {
                if(frame.Ordinal!=cars.Count||frame.BodyOffset!=prefix+17||frame.BodyOffset>end-frame.BodyLength||bytes[prefix+8]>1)throw new InvalidDataException("Current native vehicle frames do not cover their declared train/order.");
                int actor=frame.LayerOffset-29,nameLength=NativeDomainBytes93.Extent(bytes,actor+30,1024*1024),nameOffset=actor+34;
                string name=new UTF8Encoding(false,true).GetString(bytes,nameOffset,nameLength-1);int tc=checked(nameOffset+nameLength);
                int bodyEnd=frame.BodyOffset+frame.BodyLength;
                if(tc>bodyEnd-5||NativeDomainBytes93.U(bytes,tc)!=2||bytes[tc+4]>1)throw new InvalidDataException("Vehicle has an invalid actual Trackside2 boundary.");
                bool legacy=bytes[tc+4]!=0;tc+=5;if(legacy)tc=checked(tc+8);
                if(tc>bodyEnd-36||NativeDomainBytes93.U(bytes,tc)!=0||NativeDomainBytes93.U(bytes,tc+12)>1)throw new InvalidDataException("Vehicle track-coordinate/coupler fields are truncated or invalid.");
                uint handle=NativeDomainBytes93.U(bytes,tc+4),distance=NativeDomainBytes93.U(bytes,tc+8);float d=BitConverter.UInt32BitsToSingle(distance);
                if(handle>int.MaxValue||!float.IsFinite(d)||d<0)throw new InvalidDataException("Edited vehicle is not on a valid native source handle/arc.");
                var pose=NativeDomainBytes93.Coordinate(bytes,actor+1);NativeDomainBytes93.RequireFinite(pose);byte[] body=bytes.AsSpan(frame.BodyOffset,frame.BodyLength).ToArray();
                cars.Add(new(member,row.Id,frame.Ordinal,frame.Resource,bytes[prefix+8]!=0,name,frame.BodyOffset,frame.BodyLength,tc,pose,NativeDomainBytes93.U(bytes,actor+17),frame.Layer,new((int)handle,d,NativeDomainBytes93.U(bytes,tc+12)!=0),legacy,bytes[tc+34]!=0,bytes[tc+35]!=0,NativeDomainBytes93.Hash(body),new(body)));
                prefix=bodyEnd;
            }
            if(cars.Count!=count)throw new InvalidDataException("Native vehicle population omitted or added an unframed declared member.");
            byte[] record=block.AsSpan(row.Offset,20+row.PayloadLength).ToArray();result.Add(new(new(member,row.Id),offset+row.Offset,version,head,cars.AsReadOnly(),NativeDomainBytes93.Hash(record),new(record)));
        }
    }
}

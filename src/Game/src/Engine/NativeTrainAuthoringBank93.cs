using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.Backend20;

namespace TrainzLab.Engine.Surveyor.TrainAuthoring;

public readonly record struct NativeEditorTrainKey93(bool Session,uint Id);
public sealed record NativeEditorVehicle93(int Ordinal,SurveyorNativeKuid Resource,bool Reversed,string Name,byte Layer,NativeTrackCoordinate Coordinate,int PrefixOffset,int BodyOffset,int BodyLength,int ActorOffset,int NameOffset,int NameLength,int CoordinateOffset)
{
    // When present, offsets use the physical profile4 member rather than the legacy container record.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public uint? HighlandActor98 { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? RunningNumber98 { get; init; }
}
public sealed record NativeEditorTrain93(NativeEditorTrainKey93 Key,string Sha256,IReadOnlyList<NativeEditorVehicle93> Vehicles,int TailOffset);

/// <summary>Exact train container/profile-block writer. Undecoded TrainControls
/// and vehicle state is retained byte-for-byte. Variable names rewrite only their
/// length-framed native fields and enclosing declared lengths.</summary>
public sealed class NativeTrainAuthoringBank93
{
    private readonly byte[] original;
    private byte[] current;
    // Original empty mode-16 TrainControls container once its registry exists.
    private static readonly byte[] EmptyProfileTrains98 = Convert.FromHexString(
        "0500000009000000ffffffff10000000ebceedfe0500000009000000ffffffff");
    public bool Session {get;}
    private readonly bool absentProfile98;
    private readonly bool localSessionTrains98;
    public NativeTrainAuthoringBank93(byte[] native,bool session) : this(native, session, false) { }
    internal NativeTrainAuthoringBank93(byte[] native,bool session,bool absentProfile98,bool localSessionTrains98=false)
    {
        if (localSessionTrains98 && (!session || absentProfile98))
            throw new InvalidDataException("A local train container requires its own session bank.");
        this.localSessionTrains98 = localSessionTrains98;
        this.absentProfile98 = absentProfile98;
        if (absentProfile98 && (!session || native.Length != 0))
            throw new InvalidDataException("An absent session bank cannot own train bytes.");
        Session=session;original=(byte[])native.Clone();current=(byte[])native.Clone();_=Read();
    }
    internal static uint U(byte[] b,int p)=>BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(p,4));
    internal static void W(byte[] b,int p,uint v)=>BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(p,4),v);
    internal static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    private (int Start,int Length) Block(byte[] bytes)
    {
        if (absentProfile98)
        {
            if (bytes.Length != 0) throw new InvalidDataException("Map-only editing cannot restore session train bytes.");
            return (0, 0);
        }
        if(!Session || localSessionTrains98)return(0,bytes.Length);var blocks=NativeVehiclePopulation93.ProfileBlocks(bytes);return blocks[2];
    }
    private void PublishBlock(byte[] block)
    {
        var range=Block(current);if(!Session || localSessionTrains98){current=(byte[])block.Clone();return;}
        using var output=new MemoryStream();output.Write(current,0,range.Start-4);output.Write(BitConverter.GetBytes((uint)block.Length));output.Write(block);output.Write(current,range.Start+range.Length,current.Length-range.Start-range.Length);current=output.ToArray();
    }
    public byte[] Capture()=>(byte[])current.Clone();
    internal void Restore(byte[] actual){_=Decode(actual);current=(byte[])actual.Clone();}
    public IReadOnlyList<NativeEditorTrain93> Read()=>Decode(current);
    private IReadOnlyList<NativeEditorTrain93> Decode(byte[] bytes)
    {
        var range=Block(bytes);
        if (Session && range.Length == 0) return [];
        byte[] block=bytes.AsSpan(range.Start,range.Length).ToArray();var container=new SurveyorNativeRecords(block);if(container.EndOffset!=block.Length)throw new InvalidDataException("Unconsumed native train container.");
        var frames=new SurveyorTrainLayers20(block).Members;var result=new List<NativeEditorTrain93>();
        foreach(var train in container.Records)
        {
            var vehicles=new List<NativeEditorVehicle93>();int tail=train.PayloadOffset+28;
            foreach(var frame in frames.Where(m=>m.TrainId==train.Id).OrderBy(m=>m.Ordinal))
            {
                int actor=frame.LayerOffset-29,n=checked((int)U(block,actor+30)),name=actor+34,end=frame.BodyOffset+frame.BodyLength,q=checked(name+n);
                if(q>end-5||U(block,q)!=2||block[q+4]>1)throw new InvalidDataException("Vehicle Trackside2 frame is invalid.");bool extra=block[q+4]!=0;q+=5;if(extra)q=checked(q+8);
                if(q>end-36||U(block,q)!=0||U(block,q+12)>1)throw new InvalidDataException("Vehicle source coordinate/coupler frame is invalid.");
                float distance=BitConverter.UInt32BitsToSingle(U(block,q+8));if(!float.IsFinite(distance)||distance<0||U(block,q+4)>int.MaxValue)throw new InvalidDataException("Vehicle native source coordinate is invalid.");
                int record=train.Offset;
                var number = NativeVehicleNumberField98.Read(block.AsSpan(frame.BodyOffset, frame.BodyLength), q - frame.BodyOffset);
                vehicles.Add(new(frame.Ordinal,frame.Resource,block[frame.BodyOffset-9]!=0,new UTF8Encoding(false,true).GetString(block,name,n-1),frame.Layer,new((int)U(block,q+4),distance,U(block,q+12)!=0),frame.BodyOffset-17-record,frame.BodyOffset-record,frame.BodyLength,actor-record,name-record,n,q-record)
                { RunningNumber98 = number.IsEmpty ? null : NativeVehicleNumberField98.Logical(number) });
                tail=frame.BodyOffset+frame.BodyLength;
            }
            byte[] row=block.AsSpan(train.Offset,20+train.PayloadLength).ToArray();if(U(block,train.PayloadOffset+4)==9&&vehicles.Count>0)_=new NativeTrainTrailer93(block.AsSpan(tail,train.PayloadOffset+train.PayloadLength-tail).ToArray(),vehicles.Count);result.Add(new(new(Session,train.Id),Hash(row),vehicles.AsReadOnly(),tail-train.Offset));
        }
        return result.AsReadOnly();
    }
    internal byte[] Record(uint id)
    {var r=Block(current);byte[] block=current.AsSpan(r.Start,r.Length).ToArray();var row=new SurveyorNativeRecords(block).Records.Single(t=>t.Id==id);return block.AsSpan(row.Offset,20+row.PayloadLength).ToArray();}
    internal void Put(uint id,byte[]? record)
    {
        if (absentProfile98) throw new InvalidOperationException("The map has no editable session train bank.");
        var range=Block(current);
        if (Session && range.Length == 0 && record is null) throw new KeyNotFoundException("Native train is absent.");
        byte[] block = Session && range.Length == 0 ? EmptyProfileTrains98 : current.AsSpan(range.Start,range.Length).ToArray();
        var container=new SurveyorNativeRecords(block);int end=container.Records.Count==0?8:container.Records.Max(r=>r.PayloadOffset+r.PayloadLength);
        if(block.Length-end!=24||U(block,end)!=uint.MaxValue||U(block,end+4)!=16||U(block,end+8)!=0xfeedceeb||U(block,end+12)!=5||U(block,end+16)!=container.ContainerMember||U(block,end+20)!=uint.MaxValue)throw new NotSupportedException("Train allocation requires the real decoded mode0 reserved-ID tail.");
        if(record is not null&&(U(record,0)!=id||U(record,4)!=0x74724374||record.Length!=20+U(record,16)))throw new InvalidDataException("Foreign native train record contribution.");
        var rows=container.Records.ToDictionary(r=>r.Id,r=>block.AsSpan(r.Offset,20+r.PayloadLength).ToArray());
        if ((rows.TryGetValue(id, out var currentRecord) && SurveyorTrainLayers20.IsRetainedVehicle13Train98(currentRecord)) ||
            (record is not null && SurveyorTrainLayers20.IsRetainedVehicle13Train98(record)))
            throw new NotSupportedException("The retained Trainz 12 Vehicle13 formation is read-only.");
        if(record is null){if(!rows.Remove(id))throw new KeyNotFoundException("Native train is absent.");}else rows[id]=(byte[])record.Clone();
        if (localSessionTrains98 && rows.Count == 0)
        {
            PublishBlock(Array.Empty<byte>());
            return;
        }
        using var output=new MemoryStream();output.Write(block,0,8);foreach(var row in container.Records.Where(r=>rows.ContainsKey(r.Id)))output.Write(rows[row.Id]);foreach(var row in rows.Where(p=>!container.Records.Any(r=>r.Id==p.Key)).OrderBy(p=>p.Key))output.Write(row.Value);output.Write(block,end,block.Length-end);byte[] next=output.ToArray();
        var before=current;try{PublishBlock(next);_=Read();}catch{current=before;throw;}
    }
    internal void SortNativeIds98()
    {
        var range = Block(current);
        if (Session && range.Length == 0) return;
        byte[] block = current.AsSpan(range.Start, range.Length).ToArray();
        var container = new SurveyorNativeRecords(block);
        var rows = container.Records.OrderBy(row => row.Id).ToArray();
        if (rows.SequenceEqual(container.Records)) return;
        using var output = new MemoryStream();
        output.Write(block, 0, 8);
        foreach (var row in rows)
            output.Write(block, row.Offset, 20 + row.PayloadLength);
        int end = rows.Max(row => row.PayloadOffset + row.PayloadLength);
        output.Write(block, end, block.Length - end);
        PublishBlock(output.ToArray());
    }

    internal static byte[] Rename(byte[] record,NativeEditorVehicle93 frame,string actualName)
    {
        if(actualName.Contains('\0'))throw new ArgumentException("Vehicle name cannot contain NUL.");byte[] name=new UTF8Encoding(false,true).GetBytes(actualName+"\0");if(name.Length>1024*1024)throw new ArgumentException("Vehicle name exceeds original bounded string field.");
        using var output=new MemoryStream();output.Write(BitConverter.GetBytes((uint)name.Length));output.Write(name);
        return ReplaceField98(record, frame, frame.NameOffset - 4, frame.NameLength + 4, output.ToArray());
    }

    internal static byte[] SetRunningNumber98(byte[] record, NativeEditorVehicle93 frame, string value)
    {
        var number = NativeVehicleNumberField98.Read(record.AsSpan(frame.BodyOffset, frame.BodyLength),
            frame.CoordinateOffset - frame.BodyOffset);
        if (number.IsEmpty) throw new InvalidDataException("The vehicle has no admitted running-number archive field.");
        if (NativeVehicleNumberField98.Logical(number) == value) return record;
        return ReplaceField98(record, frame, frame.CoordinateOffset + NativeVehicleNumberField98.FromCoordinate,
            number.Length, NativeVehicleNumberField98.Encode(value));
    }

    private static byte[] ReplaceField98(byte[] record, NativeEditorVehicle93 frame, int start, int before, byte[] after)
    {
        using var output = new MemoryStream();
        output.Write(record.AsSpan(0, start));
        output.Write(after);
        output.Write(record.AsSpan(start + before));
        var next = output.ToArray();
        int delta = after.Length - before;
        W(next, 16, checked((uint)((long)U(record, 16) + delta)));
        W(next, frame.BodyOffset - 4, checked((uint)(U(record, frame.BodyOffset - 4) + (long)delta)));
        return next;
    }
}

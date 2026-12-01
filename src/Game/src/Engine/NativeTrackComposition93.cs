using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.Backend20;

namespace TrainzLab.Engine;

/// <summary>Explicit runtime graph view of both validated banks. Never saved as
/// either bank, and never used as either bank's original/effective byte identity.</summary>
public sealed class NativeTrackComposition93
{
    private readonly byte[] bytes;
    public string RouteSha256 {get;}
    public string SessionSha256 {get;}
    public string GraphSha256 {get;}
    public AuthoredRouteData Source {get;}
    public NativeTrackComposition93(NativeTrackBank93 route,NativeTrackBank93 session)
    {
        if(route.Session||!session.Session)throw new ArgumentException("Native graph composition banks are reversed.");
        byte[] a=route.Bytes(),b=session.Bytes();RouteSha256=NativeEditedSnapshot93.Hash(a);SessionSha256=NativeEditedSnapshot93.Hash(b);
        if (a.AsSpan().StartsWith("HPT1"u8))
        {
            if (!AuthoredRouteData.IsCanonicalEmptyTrack98(b))
                throw new NotSupportedException("Highland session track geometry requires its original empty bank.");
            bytes = a;
            GraphSha256 = RouteSha256;
            Source = AuthoredRouteData.Read(bytes, SurveyorNativeTrack.HighlandTrackSha98);
            return;
        }
        var al=new SurveyorNativeRecords(a,0,2);var ak=new SurveyorNativeRecords(a,al.EndOffset);
        var bl=new SurveyorNativeRecords(b,0,2);var bk=new SurveyorNativeRecords(b,bl.EndOffset);
        // The editor authority admits only identical copies of a native
        // shared vertex. It still rejects conflicting vertices and duplicate spans.
        bytes = new SurveyorTrackBanks20(a, b).SnapshotCombined();
        GraphSha256 = NativeEditedSnapshot93.Hash(bytes);
        Source = AuthoredRouteData.Read(bytes, GraphSha256);
        int knots = ak.Records.Select(row => row.Id).Union(bk.Records.Select(row => row.Id)).Count();
        if (Source.SerializedLinks98.Count != al.Records.Count + bl.Records.Count || Source.Knots.Count != knots)
            throw new InvalidDataException("Composed native source dropped graph records.");
    }
    public byte[] CaptureGraphBytes()=>(byte[])bytes.Clone();
    private static void Container(BinaryWriter w,byte[] a,SurveyorNativeRecords first,byte[] b,SurveyorNativeRecords second)
    {
        RequirePlainTail(a,first);RequirePlainTail(b,second);
        w.Write(5u);w.Write(0u);
        foreach(var item in first.Records.Select(r=>(Bytes:a,Row:r)).Concat(second.Records.Select(r=>(Bytes:b,Row:r))).OrderBy(i=>i.Row.Id))w.Write(item.Bytes.AsSpan(item.Row.Offset,20+item.Row.PayloadLength));
        w.Write(uint.MaxValue);w.Write(16u);w.Write(0xfeedceebu);w.Write(5u);w.Write(0u);w.Write(uint.MaxValue);
    }
    private static void RequirePlainTail(byte[] bytes,SurveyorNativeRecords records)
    {
        int end=records.Records.Count==0?records.ContainerOffset+8:records.Records.Max(r=>r.Offset+20+r.PayloadLength);
        // An opaque tail cannot be flattened, concatenated or silently lost.
        uint Word(int offset)=>System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(end+offset,4));
        if(records.EndOffset-end!=24||Word(0)!=uint.MaxValue||Word(4)!=16||Word(8)!=0xfeedceeb||Word(12)!=5||Word(16)!=records.ContainerMember||Word(20)!=uint.MaxValue)throw new NotSupportedException("Current graph has an opaque membership tail requiring its actual composition reader.");
    }
}

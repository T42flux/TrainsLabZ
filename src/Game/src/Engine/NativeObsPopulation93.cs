using System.Text;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.Backend25;

namespace TrainzLab.Engine;

public sealed record NativeObsActor93(NativeDomainKey93 Key,uint Tag,SurveyorNativeKuid Resource,int IdOffset,int PayloadLength,SurveyorNativeCoordinate Position,uint YawBits,uint Rotation1Bits,uint Rotation2Bits,byte Layer,string Name,NativeTrackCoordinate? Coordinate,bool HasPrimaryWindow,uint InnerBits,uint OuterBits,string RecordSha256,NativeDomainFrame93 Record)
{
    public int? CoordinateOffset {get;init;}
    public int? TracksideOffset {get;init;}
    public int LayerRecordOffset93 {get;init;}=-1;
}

/// <summary>Every current native OBS record has one bank-qualified source owner.
/// Common fields come from the actual OBS Actor authority; subclass bytes remain
/// complete. MOTrackside2 is read at its declared boundary, never marker-scanned.</summary>
public sealed class NativeObsPopulation93
{
    public IReadOnlyDictionary<NativeDomainKey93,NativeObsActor93> Actors {get;}
    public IReadOnlyDictionary<NativeDomainKey93,NativeObsActor93> OriginalActors {get;}
    public IReadOnlyList<NativeDomainKey93> Added {get;}
    public IReadOnlyList<NativeDomainKey93> Retired {get;}
    public IReadOnlyList<NativeDomainKey93> Changed {get;}
    public NativeObsPopulation93(IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> current)
    {
        var before=new Dictionary<NativeDomainKey93,NativeObsActor93>();var after=new Dictionary<NativeDomainKey93,NativeObsActor93>();
        foreach(string member in new[]{"route/mapfile.obs","session/profile.obs"})
        {Decode(member,original[member],before);Decode(member,current[member],after);}
        Actors=new System.Collections.ObjectModel.ReadOnlyDictionary<NativeDomainKey93,NativeObsActor93>(after);
        OriginalActors=new System.Collections.ObjectModel.ReadOnlyDictionary<NativeDomainKey93,NativeObsActor93>(before);
        Added=after.Keys.Except(before.Keys).ToArray();Retired=before.Keys.Except(after.Keys).ToArray();Changed=after.Where(p=>before.TryGetValue(p.Key,out var old)&&old.RecordSha256!=p.Value.RecordSha256).Select(p=>p.Key).ToArray();
        foreach(var key in before.Keys.Intersect(after.Keys))
            if(before[key].Tag!=after[key].Tag||before[key].Resource!=after[key].Resource)throw new InvalidDataException("A surviving native OBS key changed its subclass/resource; retire/create must allocate an actual distinct native key.");
    }
    internal static bool SameLayerMergeActor98(NativeObsActor93 original,NativeObsActor93 current) =>
        original.Key.Id==current.Key.Id && original.Tag==current.Tag && original.Resource==current.Resource &&
        (original.Record.Length==current.Record.Length && original.LayerRecordOffset93>=0 &&
         original.LayerRecordOffset93==current.LayerRecordOffset93 || IsPriorityRelocation98(original,current));

    private static bool IsPriorityRelocation98(NativeObsActor93 original,NativeObsActor93 current)
    {
#if TRAINZLAB_SURVEYOR_90S1
        if (!TrackPriorityMarkerState98.IsPriorityMarker(original.Resource)) return false;
        byte[] before=original.Record.Capture(), after=current.Record.Capture();
        bool keepEmptyOwner=before[28]!=0 && TrackPriorityMarkerState98.Read(before) is null;
        var beforeClean=Surveyor.ManagedS1.SurveyorTrackside97.Wrap(TrackPriorityMarkerState98.Remove(before,keepEmptyOwner));
        var afterClean=Surveyor.ManagedS1.SurveyorTrackside97.Wrap(TrackPriorityMarkerState98.Remove(after,keepEmptyOwner));
        byte[] afterBytes=afterClean.Encode();
        var afterRow=afterClean.Records.Single();
        if (!Surveyor.ManagedS1.SurveyorTrackside97.TryLayout(afterBytes,afterRow,out var layout)) return false;
        // Layer Merge validates the destination separately. Compare the rest
        // of the actor under the original bank's ordinary trackside edit law.
        afterBytes[layout.ActorCommon+29]=original.Layer;
        return Surveyor.ManagedS1.SurveyorTrackside97.PreservesAuthoredRecord98(beforeClean.Encode(),beforeClean.Records.Single(),
            afterBytes,afterRow);
#else
        return false;
#endif
    }

    internal bool TryOriginalLayerMergeActor98(NativeObsActor93 actor,out NativeObsActor93 original)
    {
        if(OriginalActors.TryGetValue(actor.Key,out original!))return true;
        string other=actor.Key.Member=="route/mapfile.obs"?"session/profile.obs":"route/mapfile.obs";
        var prior=new NativeDomainKey93(other,actor.Key.Id);
        if(!Actors.ContainsKey(prior)&&OriginalActors.TryGetValue(prior,out original!)&&
            SameLayerMergeActor98(original,actor)&&(original.Layer<64)!=(actor.Layer<64))return true;
        original=null!;
        return false;
    }

    // Compound Actor1 subtypes carry their own ordered native stretches.
    internal static bool OwnsCompositeTracks98(uint tag) => tag is 0x6d494e44 or 0x6f624372 or 0x74744f62 or 0x6d465854;

    internal static IReadOnlyList<uint> CompositeMergeTrackIds98(NativeObsActor93 actor)
    {
        if(!OwnsCompositeTracks98(actor.Tag))
            throw new ArgumentException("Expected an original composite track actor.",nameof(actor));
        byte[] bytes=actor.Record.Capture();
        if(actor.LayerRecordOffset93<0 || actor.LayerRecordOffset93>bytes.Length-5)
            throw new InvalidDataException("Missing original composite Actor1 layer boundary.");
        int nameSize=NativeDomainBytes93.Extent(bytes,actor.LayerRecordOffset93+1,1024*1024);
        int suffix=checked(actor.LayerRecordOffset93+5+nameSize);
        if(suffix>bytes.Length-12||NativeDomainBytes93.U(bytes,suffix)!=0)
            throw new NotSupportedException("Unknown original composite OBS suffix.");
        int vertexCount=NativeDomainBytes93.Extent(bytes,suffix+4,(bytes.Length-suffix-12)/4);
        int stretchCountAt=checked(suffix+8+4*vertexCount);
        int stretchCount=NativeDomainBytes93.Extent(bytes,stretchCountAt,(bytes.Length-stretchCountAt-4)/4);
        var handles=new uint[stretchCount];
        for(int index=0;index<handles.Length;index++)
            handles[index]=NativeDomainBytes93.U(bytes,stretchCountAt+4+4*index);
        return Array.AsReadOnly(handles);
    }

    internal bool IsDormantCarriedTrackside98(NativeObsActor93 actor, TrainzLab.Assets.AuthoredRouteData source)
    {
        if (actor.Coordinate is not { Edge: >= 0 } coordinate ||
            !source.SerializedLinks98.TryGetValue((uint)coordinate.Edge, out var span) || !span.IsDetached98)
            return false;
        RequireDormantCarriedFrame98(actor);
        return true;
    }

    internal bool IsCollapsedCarriedTrackside98(NativeObsActor93 actor, NativeAuthoredRouteBinding binding)
    {
        if (actor.Coordinate is not { Edge: >= 0 } coordinate) return false;
        uint handle = (uint)coordinate.Edge;
        var source = binding.Source;
        if (!source.CompositeParents.ContainsKey(handle) ||
            !source.Links.TryGetValue(handle, out var span) || span.Kind != "tSkt") return false;
        var start = source.Knots[span.Start].Point;
        var end = source.Knots[span.End].Point;
        if (start.Sector != end.Sector || start.Position != end.Position) return false;
        var curve = binding.Catalog.Build(handle);
        if (curve.Curve?.Length != 0 || curve.TraversalLength != 0) return false;

        // ANG1 keeps the old handle and facing. Its last Actor1 position is
        // exactly the shared knot. The saved distance may exceed the closed arc.
        var knot = SurveyorNativeCoordinate.FromLocal((short)start.Sector, (short)(start.Sector >> 16),
            start.Position.X, start.Position.Y, start.Position.Z);
        if (actor.Tag is not (0x73674f62 or 0x74734f32) || !actor.Position.Bytes().AsSpan().SequenceEqual(knot.Bytes()) ||
            !TryOriginalLayerMergeActor98(actor, out var original) || original.Coordinate is not { } previous ||
            previous.Edge != coordinate.Edge || previous.Flipped != coordinate.Flipped ||
            actor.LayerRecordOffset93 < 28 || actor.LayerRecordOffset93 != original.LayerRecordOffset93 ||
            actor.CoordinateOffset is not int currentOffset || original.CoordinateOffset is not int originalOffset ||
            currentOffset - actor.IdOffset != originalOffset - original.IdOffset)
            throw new InvalidDataException("Closed carried trackside has no matching original point and Actor1 frame: " + actor.Key);

        byte[] expected = original.Record.Capture();
        byte[] actual = actor.Record.Capture();
        if (expected.Length != actual.Length)
            throw new InvalidDataException("Closed carried trackside changed its original extent: " + actor.Key);
        int positionOffset = actor.LayerRecordOffset93 - 28;
        actual.AsSpan(positionOffset, 16).CopyTo(expected.AsSpan(positionOffset));
        int distanceOffset = currentOffset - actor.IdOffset + 8;
        actual.AsSpan(distanceOffset, 4).CopyTo(expected.AsSpan(distanceOffset));
        expected[actor.LayerRecordOffset93] = actor.Layer;
        if (!actual.AsSpan().SequenceEqual(expected))
            throw new InvalidDataException("Closed carried trackside changed outside its original refit fields: " + actor.Key);
        return true;
    }

    internal void RequireDormantCarriedFrame98(NativeObsActor93 actor)
    {
        if (actor.Tag is not (0x6a6e4f62 or 0x73674f62) || actor.Position != default ||
            !TryOriginalLayerMergeActor98(actor, out var original) ||
            actor.LayerRecordOffset93 < 28 || actor.LayerRecordOffset93 != original.LayerRecordOffset93)
            throw new InvalidDataException("Detached carried trackside has no matching original Actor1 frame: " + actor.Key);

        byte[] expected = original.Record.Capture();
        // Actor1 stores the 16-byte position immediately before its three
        // rotation words and layer. The detached writer retains every other byte.
        expected.AsSpan(actor.LayerRecordOffset93 - 28, 16).Clear();
        if (original.Key != actor.Key) expected[actor.LayerRecordOffset93]=actor.Layer;
        if (!actor.Record.Capture().AsSpan().SequenceEqual(expected))
            throw new InvalidDataException("Detached carried trackside changed outside the original Actor1 position: " + actor.Key);
    }

    public static IReadOnlyList<NativeObsActor93> ReadBank93(string member,byte[] bytes)
    {var values=new Dictionary<NativeDomainKey93,NativeObsActor93>();Decode(member,bytes,values);return values.Values.ToList().AsReadOnly();}
    private static void Decode(string member,byte[] bytes,Dictionary<NativeDomainKey93,NativeObsActor93> output)
    {
        var doc=new SurveyorNativeRecords(bytes,0,9);if(doc.EndOffset!=bytes.Length)throw new InvalidDataException("Unconsumed native OBS container suffix.");
        foreach(var row in doc.Records)
        {
            var common=SurveyorObsLayerAuthority25.Read(bytes,row);int actor=common.LayerOffset-29;
            uint yaw=NativeDomainBytes93.U(bytes,actor+17),r1=NativeDomainBytes93.U(bytes,actor+21),r2=NativeDomainBytes93.U(bytes,actor+25);string name="";
            NativeTrackCoordinate? coordinate=null;int? coordinateOffset=null,tracksideOffset=null;bool window=false;uint inner=0,outer=0;
            if(row.Tag!=0x6d6f6273)
            {
                int n=NativeDomainBytes93.Extent(bytes,actor+30,1024*1024);name=new UTF8Encoding(false,true).GetString(bytes,actor+34,n-1);int suffix=checked(actor+34+n);
                if(row.Tag is 0x6a6e4f62 or 0x73674f62 or 0x74734f32)
                {
                    tracksideOffset=suffix;
                    int end=checked(row.PayloadOffset+row.PayloadLength);
                    if(suffix>end-5||NativeDomainBytes93.U(bytes,suffix)!=2||bytes[suffix+4]>1)throw new InvalidDataException("Native attached owner lost its actual MOTrackside2 prefix.");
                    window=bytes[suffix+4]!=0;suffix+=5;
                    if(window){if(suffix>end-8)throw new InvalidDataException("Truncated primary owner range.");inner=NativeDomainBytes93.U(bytes,suffix);outer=NativeDomainBytes93.U(bytes,suffix+4);suffix+=8;}
                    if(suffix>end-16||NativeDomainBytes93.U(bytes,suffix)!=0||NativeDomainBytes93.U(bytes,suffix+12)>1)throw new InvalidDataException("Native attached owner has an invalid TrackCoordinate0.");
                    uint handle=NativeDomainBytes93.U(bytes,suffix+4),distance=NativeDomainBytes93.U(bytes,suffix+8);float d=BitConverter.UInt32BitsToSingle(distance);bool forward=NativeDomainBytes93.U(bytes,suffix+12)!=0;
                    coordinateOffset=suffix;
                    bool released=handle==uint.MaxValue&&distance==0&&!forward;
                    if(!released&&(handle>int.MaxValue||!float.IsFinite(d)||d<0))throw new InvalidDataException("Native attached owner has an invalid handle/arc input.");coordinate=new(unchecked((int)handle),d,forward);
                }
            }
            var key=new NativeDomainKey93(member,row.Id);byte[] record=bytes.AsSpan(row.Offset,20+row.PayloadLength).ToArray();
            if(!output.TryAdd(key,new(key,row.Tag,row.Asset,row.Offset,row.PayloadLength,common.Position,yaw,r1,r2,common.Layer,name,coordinate,window,inner,outer,NativeDomainBytes93.Hash(record),new(record)){CoordinateOffset=coordinateOffset,TracksideOffset=tracksideOffset,LayerRecordOffset93=common.LayerOffset-row.Offset}))throw new InvalidDataException("Duplicate bank-qualified native OBS key.");
        }
    }
}

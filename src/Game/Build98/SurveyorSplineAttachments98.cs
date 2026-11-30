#if TRAINZLAB_SURVEYOR_90S1
using System.IO;
using TrainzLab.Engine.Surveyor.Backend25;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.ManagedS1;

public sealed partial class SurveyorS1Source
{
    private readonly HashSet<uint> _detachedMoveActors98 = new();
    private readonly HashSet<(uint Actor, uint Owner, uint Facing)> _bridgeJunctionSuccessors98 = new();
    private sealed record EmptySplineAttachmentQuery98(long Generation,bool BridgeJunctions,bool StockJunctions,HashSet<uint> Handles);
    private EmptySplineAttachmentQuery98? _emptySplineAttachmentQuery98;
    internal int EmptySplineAttachmentReuses98 { get; private set; }

    internal void AppendSplineAttachments98(IReadOnlyCollection<uint> spans, bool bridgeJunctions,
        List<SurveyorEditorSession.SplineAttachment98> result,bool stockJunctions=false)
    {
        Ready();
        if (StrokeOpen && _emptySplineAttachmentQuery98 is { } prior && prior.Generation==Generation &&
            prior.BridgeJunctions==bridgeJunctions && prior.StockJunctions==stockJunctions && prior.Handles.SetEquals(spans))
        {
            EmptySplineAttachmentReuses98++;
            return;
        }
        int originalCount=result.Count;
        byte[] bytes = _bytes;
        foreach (var row in _currentObsRows98)
        {
            if (bridgeJunctions && TryBridgeJunctionAttachment98(bytes,row,out int anchor,out int track))
            {
                uint owner = NativeBytes.U32(bytes,track+4);
                if (spans.Contains(owner))
                    result.Add(new(this,row.Id,owner,NativeBytes.F32(bytes,track+8),
                        NativeBytes.U32(bytes,track+12)!=0,SurveyorNativeCoordinate.Read(bytes,anchor+1),
                        row.Asset,NativeBytes.F32(bytes,anchor+25)));
                continue;
            }
            if (stockJunctions && row.Tag==StockJunctionTag98 && HasDirectStockJunctionIdentity98(row.Id) &&
                TryReadStockJunctionMotion98(bytes,row,out var stock,out var coordinateStock))
            {
                var handleStock = (uint)coordinateStock.Edge;
                if (spans.Contains(handleStock))
                    result.Add(new(this,row.Id,handleStock,coordinateStock.Distance,coordinateStock.Flipped,
                        stock.Position,row.Asset) { TracksideHeight=BitConverter.UInt32BitsToSingle(stock.Rotation2Bits) });
                continue;
            }
            if (!SurveyorTrackside97.TryLayout(bytes,row,out var layout))
                continue;
            var coordinate = SurveyorTrackside97.Coordinate(bytes,layout);
            uint handle = unchecked((uint)coordinate.Handle);
            if (!spans.Contains(handle)) continue;
            if (!SurveyorTrackside97.TryPose(bytes,row,out var position,out _,out _,out uint heightWord,out _))
                throw new InvalidOperationException("The spline carries an unreadable native attachment.");
            // Original OBS writer stores the runtime +0x84 elevation in Actor1 +25.
            float height = BitConverter.UInt32BitsToSingle(heightWord);
            result.Add(new(this,row.Id,handle,coordinate.Distance,coordinate.Forward,position,row.Asset)
                { TracksideHeight = float.IsFinite(height) ? height : null });
        }
        if (StrokeOpen && result.Count==originalCount)
            _emptySplineAttachmentQuery98=new(Generation,bridgeJunctions,stockJunctions,spans.ToHashSet());
    }

    internal static bool IsSupportedDetachedMoveActor98(NativeObsActor93 actor)
        => IsSupportedDetachedMoveActorFrame98(actor.Tag, actor.Resource, actor.PayloadLength) &&
            actor.CoordinateOffset.HasValue && actor.LayerRecordOffset93 >= 28;

    private static bool IsSupportedDetachedMoveActorFrame98(uint tag, SurveyorNativeKuid resource, int bytes)
        => (tag == 0x73674f62 && resource == new SurveyorNativeKuid(5656, unchecked((uint)-12)) && bytes == 83) ||
            (tag == 0x6a6e4f62 && resource == new SurveyorNativeKuid(100553, uint.MaxValue) && bytes == 103);

    internal void ResetDetachedMoveActors98(string member, IReadOnlySet<uint> lanes)
    {
        Ready();
        byte[] next = (byte[])_bytes.Clone();
        var updated = new List<uint>();
        foreach (var actor in NativeObsPopulation93.ReadBank93(member, _bytes))
        {
            if (actor.Coordinate is not { } coordinate || !lanes.Contains(unchecked((uint)coordinate.Edge))) continue;
            if (!IsSupportedDetachedMoveActor98(actor))
                throw new NotSupportedException("The detached lane has an unsupported attached object.");
            // ANG1 retains both object and TrackCoordinate on the detached
            // lane. It clears only Actor1's sector and XYZ position words.
            next.AsSpan(actor.IdOffset + actor.LayerRecordOffset93 - 28, 16).Clear();
            updated.Add(actor.Key.Id);
        }
        if (updated.Count == 0) return;
        Apply(next, updated.ToArray(), "Reset detached bridge attachment positions");
        _detachedMoveActors98.UnionWith(updated);
    }

    private void NormalizeDetachedMoveActor98(byte[] original, SurveyorNativeRecord before,
        byte[] edited, SurveyorNativeRecord after)
    {
        if (!_detachedMoveActors98.Contains(before.Id) ||
            !IsSupportedDetachedMoveActorFrame98(before.Tag, before.Asset, before.PayloadLength) ||
            before.Tag != after.Tag || before.Asset != after.Asset || before.PayloadLength != after.PayloadLength)
            return;
        var position = edited.AsSpan(SurveyorObsLayerAuthority25.Read(edited, after).LayerOffset - 28, 16);
        foreach (byte value in position)
            if (value != 0) return;
        original.AsSpan(SurveyorObsLayerAuthority25.Read(original, before).LayerOffset - 28, 16).CopyTo(position);
    }

    internal static bool IsBridgeJunctionAttachment98(SurveyorNativeRecord row)
        => row.Tag==0x6a6e4f62&&row.Asset==new SurveyorNativeKuid(28155,46415);

    internal static bool TryBridgeJunctionAttachment98(byte[] bytes,SurveyorNativeRecord row,
        out int actor,out int coordinate)
    {
        actor=coordinate=0;
        if(!IsBridgeJunctionAttachment98(row))return false;
        var wire=SurveyorJunctionWire25.Read(bytes.AsSpan(row.Offset,20+row.PayloadLength));
        actor=SurveyorObsLayerAuthority25.Read(bytes,row).LayerOffset-29;
        coordinate=row.PayloadOffset+wire.MapObjectPrefix.Length+5+(wire.HasPrimaryWindow?8:0);
        return true;
    }

    private bool NormalizeBridgeJunctionAttachment98(byte[] original,SurveyorNativeRecord before,
        byte[] edited,SurveyorNativeRecord after, bool saving, Func<uint,uint,bool?>? splitProof)
    {
        if(!TryBridgeJunctionAttachment98(original,before,out int oldActor,out int oldCoordinate)||
            !TryBridgeJunctionAttachment98(edited,after,out int newActor,out int newCoordinate))
            return false;
        uint oldOwner = NativeBytes.U32(original,oldCoordinate+4);
        uint newOwner = NativeBytes.U32(edited,newCoordinate+4);
        uint oldFacing = NativeBytes.U32(original,oldCoordinate+12);
        uint newFacing = NativeBytes.U32(edited,newCoordinate+12);
        if (oldOwner != newOwner)
        {
            if (newFacing > 1) return false;
            if (saving)
            {
                if (!_bridgeJunctionSuccessors98.Contains((after.Id,newOwner,newFacing))) return false;
            }
            else if (splitProof?.Invoke(oldOwner,newOwner) is not bool reversed ||
                newFacing != (oldFacing ^ (reversed ? 1u : 0u))) return false;
        }
        else if (oldFacing != newFacing) return false;
        float distance=NativeBytes.F32(edited,newCoordinate+8);
        if(distance<0||!float.IsFinite(distance))return false;
        Array.Copy(original,oldActor+1,edited,newActor+1,16);
        Array.Copy(original,oldCoordinate+4,edited,newCoordinate+4,12);
        return true;
    }

    internal void ApplySplineAttachments98(
        IReadOnlyList<(uint Id,uint Handle,float Distance,SurveyorNativeCoordinate Position)> updates,
        bool bridgeJunctions=false,
        IReadOnlyDictionary<uint,(uint Old,uint First,uint Second)>? bridgeSplits=null,bool stockJunctions=false,
        IReadOnlyDictionary<uint,bool>? splitFacings=null)
    {
        Ready();
        var bytes=(byte[])_bytes.Clone();
        var updated=new List<uint>(updates.Count);
        var successors = new List<(uint Actor, uint Owner, uint Facing)>();
        var stockRevisions = new List<SurveyorJunctionWire25>();
        foreach(var row in updates)
        {
            Position(row.Position);
            if(!float.IsFinite(row.Distance)||row.Distance<0)
                throw new InvalidDataException("The native spline attachment changed during its edit.");
            int actor,coordinate;
            if (stockJunctions && HasDirectStockJunctionIdentity98(row.Id))
            {
                stockRevisions.Add(NativeStockRefit98(row.Id,row.Handle,row.Distance,row.Position,bytes));
                updated.Add(row.Id);
                continue;
            }
            if(TryTrackside97(row.Id,out var source,out var layout))
            {
                actor=layout.ActorCommon;
                coordinate=layout.Coordinate;
            }
            else
            {
                if (!bridgeJunctions || source is null ||
                    !TryBridgeJunctionAttachment98(_bytes, source, out actor, out coordinate))
                    throw new InvalidDataException("The native spline attachment changed during its edit.");
                uint oldOwner = NativeBytes.U32(_bytes, coordinate + 4);
                if (oldOwner != row.Handle)
                {
                    if (bridgeSplits is null || !bridgeSplits.TryGetValue(oldOwner, out var split) ||
                        (split.First != row.Handle && split.Second != row.Handle))
                        throw new InvalidDataException("The native bridge junction has no matching split successor.");
                    uint facing = splitFacings is not null && splitFacings.TryGetValue(row.Id, out bool forward)
                        ? (forward ? 1u : 0u) : NativeBytes.U32(_bytes,coordinate+12);
                    successors.Add((row.Id,row.Handle,facing));
                }
            }
            if (splitFacings is not null && splitFacings.TryGetValue(row.Id, out bool splitForward))
                NativeBytes.U32(bytes,coordinate+12,splitForward ? 1u : 0u);
            row.Position.Bytes().CopyTo(bytes,actor+1);
            NativeBytes.U32(bytes,coordinate+4,row.Handle);
            NativeBytes.F32(bytes,coordinate+8,row.Distance);
            updated.Add(row.Id);
        }
        Apply(bytes,updated.ToArray(),"Rebind spline attachments");
        _bridgeJunctionSuccessors98.UnionWith(successors);
        foreach (var revision in stockRevisions) RememberStockJunctionMotion98(revision.Id,revision);
    }

    internal static bool RestoreSplineAttachment98(byte[] original,SurveyorNativeRecord before,
        byte[] edited,SurveyorNativeRecord after)
    {
        if(before.Tag!=after.Tag||before.Asset!=after.Asset||
            !SurveyorTrackside97.TryLayout(original,before,out var a)||
            !SurveyorTrackside97.TryLayout(edited,after,out var b)||
            !SurveyorTrackside97.TryPose(edited,after,out var position,out uint yaw,out _,out _,out _))
            return false;
        var coordinate=SurveyorTrackside97.Coordinate(edited,b);
        if(coordinate.Handle<0||!float.IsFinite(coordinate.Distance)||coordinate.Distance<0||
            !float.IsFinite(position.X)||!float.IsFinite(position.Y)||!float.IsFinite(position.Z)||
            !float.IsFinite(BitConverter.UInt32BitsToSingle(yaw))||NativeBytes.U32(edited,b.Coordinate+12)>1)
            return false;
        Array.Copy(original,a.ActorCommon+1,edited,b.ActorCommon+1,20);
        Array.Copy(original,a.Coordinate+4,edited,b.Coordinate+4,12);
        return true;
    }
}
#endif

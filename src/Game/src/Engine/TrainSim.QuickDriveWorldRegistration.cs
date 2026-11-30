using System.Security.Cryptography;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed record NativeQuickDriveWorldLink(int ConsistIndex,uint NativeIdentity,byte ClassMarker,int Slot,
    string ListRole="world+0x38/managers");

public sealed partial class TrainSim
{
    private readonly Dictionary<Train,NativeManagerWorldListLink> _quickDriveManagerWorldLinks=[];
    public IReadOnlyList<NativeQuickDriveWorldLink> QuickDriveWorldLinks=>_quickDriveManagerWorldLinks
        .Select(p=>new NativeQuickDriveWorldLink(p.Key.ConsistIndex,p.Key.NativeIdentity,
            _quickDriveOrigins.First(o=>o.Value.SourceConsistIndex==p.Key.ConsistIndex).Value.ClassMarker,p.Value.Slot)).ToArray();

    /// <summary>TrackStretch Save0x600fa8 writes +11c immediately after its
    /// flags word: tSkt+40/rBkt+44. The loaded source handle identifies this
    /// byte; style/bridge height never stand in for the registration class.</summary>
    internal static byte QuickDriveTrackClass(SceneAssets assets,NativeTrackCoordinate coordinate)
        => QuickDriveTrackClass07(ReadQuickDriveTrackClassSource07(assets), coordinate);

    private static (AuthoredRouteData Source, byte[] Bytes) ReadQuickDriveTrackClassSource07(SceneAssets assets)
    {
        var source=assets.AuthoredRoute??throw new InvalidDataException("No authored track class source.");
        var bytes=UserTrackSourceInput93.ReadRouteBytes(assets);
        if(!string.Equals(Convert.ToHexString(SHA256.HashData(bytes)),source.Sha256,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Authored class input changed since route loading.");
        return (source, bytes);
    }

    private static byte QuickDriveTrackClass07((AuthoredRouteData Source, byte[] Bytes) input, NativeTrackCoordinate coordinate)
    {
        var (source, bytes) = input;
        if(!source.Links.TryGetValue(checked((uint)coordinate.Edge),out var link))
            throw new InvalidDataException("Clicked track has no authored class record.");
        int offset=checked(link.RecordOffset+(link.Kind switch{"tSkt"=>40,"rBkt"=>44,
            _=>throw new InvalidDataException("Unproven clicked-track class serialization.")}));
        if(offset<0||offset>=bytes.Length)throw new InvalidDataException("Truncated track class input.");
        return bytes[offset];
    }

    private NativeQuickDriveAdmissionStep PrepareQuickDriveWorldRegistration(NativeQuickDrivePlacementPlan plan)
    {
        if(_quickDriveManagerWorldLinks.ContainsKey(plan.Train))
            throw new InvalidDataException("The new manager already owns a WorldList link.");
        var link=new NativeManagerWorldListLink();var restore=_worldRegistrationList.CaptureTransaction();
        return new(()=>
        {
            if(_worldRegistrationList.Attach(link,plan.Train.NativeIdentity,plan.Origin.ClassMarker)<0)
                throw new InvalidDataException("The native factory manager WorldList publication failed.");
            _quickDriveManagerWorldLinks.Add(plan.Train,link);
        },()=>
        {
            _quickDriveManagerWorldLinks.Remove(plan.Train);link.WorldList=null;link.Slot=-1;restore();
        });
    }

    public void ValidateQuickDriveWorldLinks(IReadOnlyList<NativeQuickDriveWorldLink> rows,SnapshotNativeContinuation snapshot)
    {
        var origins=snapshot.QuickDriveOrigins.Select(o=>o.SourceConsistIndex).ToHashSet();
        var seen=new HashSet<int>();var slots=snapshot.Clones.Select(c=>c.WorldListSlot).ToHashSet();
        foreach(var row in rows)
        {
            var train=snapshot.Trains.SingleOrDefault(t=>t.ConsistIndex==row.ConsistIndex);
            var origin=snapshot.QuickDriveOrigins.FirstOrDefault(o=>o.SourceConsistIndex==row.ConsistIndex);
            var manager=snapshot.Managers.SingleOrDefault(m=>m.ConsistIndex==row.ConsistIndex);
            if(!seen.Add(row.ConsistIndex)||train is null||origin is null||row.NativeIdentity==0||
                row.ListRole!="world+0x38/managers"||
                manager is null||manager.ClassMarker!=row.ClassMarker||
                train.NativeIdentity!=row.NativeIdentity||origin.ClassMarker!=row.ClassMarker||row.Slot<0||
                !snapshot.World.RegistrationUsedSlots.Contains(row.Slot)||!slots.Add(row.Slot)||
                (row.Slot&1)!=(NativeWorldRegistrationList.CapturedSpawnCounter<row.ClassMarker?1:0))
                throw new InvalidDataException("Invalid original-template manager WorldList continuation.");
        }
        if(rows.Count>0&&!seen.SetEquals(origins))
            throw new InvalidDataException("A placed manager's WorldList continuation is missing.");
    }

    internal void RestoreQuickDriveWorldLinks(IReadOnlyList<NativeQuickDriveWorldLink> rows,SnapshotNativeContinuation snapshot)
    {
        ValidateQuickDriveWorldLinks(rows,snapshot);
        if(_quickDriveManagerWorldLinks.Count!=0)throw new InvalidDataException("QuickDrive WorldList owners already restored.");
        foreach(var row in rows)
        {
            var train=Trains.Single(t=>t.ConsistIndex==row.ConsistIndex);var link=new NativeManagerWorldListLink();
            _worldRegistrationList.AttachRestored(link,row.NativeIdentity,row.ClassMarker,row.Slot);
            _quickDriveManagerWorldLinks.Add(train,link);
        }
    }
}

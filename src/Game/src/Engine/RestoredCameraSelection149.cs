using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Prepare from the saved owner before any Window publication can
/// reseed it. Neither a former host nor a live Window cache is an input.</summary>
public static class RestoredCameraSelection149
{
    public sealed record Prepared(object World,string? Vehicle,int ConsistIndex,uint NativeManager,
        bool NativeClone,bool SavedMiscOwner)
    {
        public void Apply<TWorld>(TWorld world,ref TWorld? selectedWorld,ref string? selectedVehicle,
            ref int consistIndex) where TWorld:class
        {
            if(!ReferenceEquals(World,world))throw new InvalidDataException("Restored camera selection belongs to another candidate world.");
            selectedWorld=world;selectedVehicle=Vehicle;consistIndex=ConsistIndex;
        }
        public void ValidateNative(object world,uint manager)
        {
            if(!ReferenceEquals(World,world)||manager==0||NativeManager!=0&&manager!=NativeManager)
                throw new InvalidDataException("Restored camera selection lost its actual native manager.");
        }
    }

    public static Prepared Prepare(object world,IReadOnlyList<Train> trains,SessionSnapshotDoc doc)
    {
        ArgumentNullException.ThrowIfNull(world);ArgumentNullException.ThrowIfNull(trains);
        ArgumentNullException.ThrowIfNull(doc);
        bool saved=false;string? key=null;
        if(!string.IsNullOrWhiteSpace(doc.VmStatics))
        {
            using var envelope=JsonDocument.Parse(doc.VmStatics);
            if(envelope.RootElement.TryGetProperty("schema",out var schema)&&schema.GetString()==InProcessCheckpoint83.Schema)
            {
                var packet=InProcessCheckpoint83.ReadVerifiedDocument(doc.VmStatics);
                if(packet.MapId!=doc.Identity.MapId||BitConverter.DoubleToInt64Bits(packet.Clock)!=BitConverter.DoubleToInt64Bits(doc.SimClock))
                    throw new InvalidDataException("Saved camera packet belongs to another route/clock.");
                if(packet.Sections.TryGetValue("misc-tools",out var misc))
                {
                    if(misc.Schema!="direct-misc-tools83/1"||!misc.State.TryGetProperty("camera",out var camera)||
                        !camera.TryGetProperty("vehicle",out var vehicle)||vehicle.ValueKind is not(JsonValueKind.Null or JsonValueKind.String))
                        throw new InvalidDataException("Saved MiscTools camera owner is malformed.");
                    saved=true;key=vehicle.ValueKind==JsonValueKind.Null?null:vehicle.GetString();
                    if(key is not null&&string.IsNullOrWhiteSpace(key))throw new InvalidDataException("Saved camera source key is empty.");
                }
            }
            // Interpreter/legacy conversion and historical absent MiscTools use
            // only SnapshotUi's validated owner, exactly like the prospective
            // legacy MiscTools producer. Never query an old host for a default.
        }
        if(!saved)
        {
            if(CameraSaveAdmission137.UnderlyingMode(doc.Ui) is "Internal View" or "Cab interior view"&&doc.Ui.InteriorLook is {} look)
                key=look.Vehicle;
            else if(trains.Count>0)
            {
                if(doc.Ui.ConsistIndex<0||doc.Ui.ConsistIndex>=trains.Count)
                    throw new InvalidDataException("Historical camera selection has no validated train slot.");
                key=trains[doc.Ui.ConsistIndex].Vehicles.FirstOrDefault()?.SourceKey;
            }
        }
        if (key is null)
        {
            // A committed deletion can leave the roaming camera without a train
            // while other managers are still running. The two saved owners must agree.
            bool unselectedRoaming = saved && doc.Ui.ManagerCameras89 is { ActiveManagerIdentity: 0 } &&
                CameraSaveAdmission137.UnderlyingMode(doc.Ui) == "Free roaming view";
            if (trains.Count != 0 && (!unselectedRoaming || (uint)doc.Ui.ConsistIndex >= (uint)trains.Count))
                throw new InvalidDataException("Saved camera has no source vehicle for its populated selection.");
            return new(world, null, doc.Ui.ConsistIndex, 0, false, saved);
        }
        var matches=trains.SelectMany((t,index)=>t.Vehicles.Select(car=>(Train:t,Index:index,Car:car)))
            .Where(row=>row.Car.SourceKey==key).ToArray();
        if(matches.Length!=1)throw new InvalidDataException("Saved camera source vehicle is missing or duplicated in the candidate.");
        var clones=doc.Native?.Clones.Where(c=>!c.Retired&&c.Members.Contains(key)).ToArray()??[];
        var managers=doc.Native?.Trains.Where(t=>!t.Consumed&&t.Members.Contains(key)).ToArray()??[];
        if(clones.Length+managers.Length>1)throw new InvalidDataException("Saved camera has ambiguous native ownership.");
        if(doc.Native is not null&&clones.Length+managers.Length!=1)
            throw new InvalidDataException("Saved camera has no current native membership owner.");
        if(clones.Length==1)
        {
            if(clones[0].ManagerIdentity==0)throw new InvalidDataException("Saved camera clone has no native identity.");
            return new(world,key,doc.Ui.ConsistIndex,clones[0].ManagerIdentity,true,saved);
        }
        int index=managers.Length==1?managers[0].ConsistIndex:matches[0].Index;
        if(index<0||index>=trains.Count||trains[index].Consumed)
            throw new InvalidDataException("Saved camera application manager is missing or retired.");
        uint manager=managers.Length==1?managers[0].NativeIdentity:0;
        if(managers.Length==1&&manager==0)throw new InvalidDataException("Saved camera manager has no native identity.");
        return new(world,key,index,manager,false,saved);
    }
}

public sealed partial class TrainzLabWindow
{
    private RestoredCameraSelection149.Prepared? _restoredCameraSelection149;
    private void AdoptRestoredCameraSelection149(RestoredCameraSelection149.Prepared selection)
    {
        var world=_sim??throw new InvalidOperationException("No candidate world for camera selection adoption.");
        selection.Apply(world,ref _activeSelectionSim,ref _activeSelectedVehicleKey,ref _consistIndex);
        _quickDriveNativeSelection=null;
        _restoredCameraSelection149=selection;
        if(world.NativeWorld is not null)CompleteRestoredCameraSelection149();
    }
    private void CompleteRestoredCameraSelection149()
    {
        if(_restoredCameraSelection149 is not {} selection)return;
        if(_sim is null||!ReferenceEquals(selection.World,_sim))
            throw new InvalidDataException("Restored camera publication belongs to another world.");
        if(selection.Vehicle is null){_restoredCameraSelection149=null;return;}
        if(_sim.NativeWorld is not { } native)return;
        var vehicle = native.MovementWorldOrder.SingleOrDefault(car => car.SourceKey == selection.Vehicle)
            ?? throw new InvalidDataException("Restored camera has no unique current native target.");
        var target = _sim.ResolveRestoredCameraTarget98(vehicle);
        selection.ValidateNative(_sim,target.ManagerIdentity);
        if((target.Manager is NativeManagerClone)!=selection.NativeClone&&selection.NativeManager!=0)
            throw new InvalidDataException("Restored camera native owner kind changed during adoption.");
        if(target.Manager is NativeManagerClone)_quickDriveNativeSelection=target;
        else if(target.Manager is Train train)
        {
            int index=_sim.Trains.IndexOf(train);
            if(index<0||train.Consumed)throw new InvalidDataException("Restored camera has no live application manager.");
            _quickDriveNativeSelection=null;_consistIndex=index;
        }
        else throw new InvalidDataException("Restored camera target has an unsupported manager owner.");
        _activeSelectionSim=_sim;_activeSelectedVehicleKey=selection.Vehicle;
        _restoredCameraSelection149=null;
    }
}

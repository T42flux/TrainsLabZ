using System.Security.Cryptography;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    /// <summary>Fresh-process acceptance of an existing ordinary QuickDrive
    /// save. The caller supplies the untouched save in the normal state path;
    /// this scenario neither seeds nor rewrites that input.</summary>
    private void BuildQuickDrivePlacementRestoreScenario()
    {
        void Step(string name,Action? action=null,Func<bool>? done=null,int max=900)
            =>_shellSteps.Enqueue(new(){Name=name,Run=action,Done=done,MaxFrames=max});
        void Check(string name,Func<bool> predicate)=>Step("assert "+name,()=>
            RecordShellCheck(name,predicate(),_shellMessage));
        SessionSnapshotDoc? saved=null;TrainSim? authored=null;string? inputHash=null;
        Step("reference-sized fresh restore viewport",()=>
        {
            WindowState=OpenTK.Windowing.Common.WindowState.Normal;
            WindowBorder=OpenTK.Windowing.Common.WindowBorder.Hidden;Location=Vector2i.Zero;
            ClientSize=new Vector2i(3020,1440);ShellResize(3020,1440);
        },()=>ClientSize==new Vector2i(3020,1440));
        Step("load authored route before ordinary restore",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        Step("wait for fresh normal driver",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("load exact existing QuickDrive save through normal menu",()=>
        {
            PauseShell("fresh QuickDrive restore acceptance");authored=_sim;
            inputHash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ShellSavePath)));
            saved=SnapshotStore.Load(ShellSavePath,out string error)??throw new InvalidDataException(error);
            if(saved.Native is null||saved.Native.QuickDriveOrigins.Count==0)
                throw new InvalidDataException("Fresh QuickDrive acceptance requires an actual created-consist save.");
            LoadShellSession();
        });
        Check("fresh ordinary restore installs a different native world",()=>saved is not null&&
            !ReferenceEquals(authored,_sim)&&_nativeSession is{Suspended:false,Origin:NativeNormalSessionOrigin.Restored});
        Check("fresh restore retains every saved application manager and consumed flag",()=>saved is not null&&_sim is{} world&&
            world.Trains.Count==saved.Trains.Count&&saved.Trains.All(row=>
                world.Trains.Single(t=>t.ConsistIndex==row.ConsistIndex).Consumed==row.Consumed));
        Check("fresh restore constructs every saved original animation owner",()=>saved?.Native is{} native&&_sim is{} world&&
            native.Vehicles.Where(row=>row.Animation is not null).All(row=>
                world.NativeVehicleAnimations.Any(pair=>pair.Key.SourceKey==row.Id&&
                    pair.Key.NativeIdentity==row.NativeIdentity&&pair.Value.Definition.Kuid==pair.Key.Spec.Traincar)));
        Check("fresh restore retains validated created-car provenance",()=>saved?.Native is{} native&&_sim is{} world&&
            world.QuickDriveOrigins.Count==native.QuickDriveOrigins.Sum(origin=>origin.Descriptors.Count)&&
            world.QuickDriveOrigins.Keys.All(world.ValidateQuickDriveVehicleOrigin));
        Check("fresh restore retains exact saved driver instances and locations",()=>saved is not null&&_sim is{} world&&
            saved.Trains.All(row=>row.Driver is{} driver?
                world.Trains.Single(t=>t.ConsistIndex==row.ConsistIndex).Driver is{} actual&&
                    actual.IdentityKey==driver.IdentityKey&&actual.VehicleKey==driver.VehicleKey:
                world.Trains.Single(t=>t.ConsistIndex==row.ConsistIndex).Driver is null));
        Check("fresh restore releases prior placement browser references",()=>!QuickDrivePlacementOpen&&
            _quickDriveLastPlacedTrain is null&&_quickDriveLastPlacedCars.Count==0&&_quickDriveCreatedDriver is null&&
            !_quickDriveReversePending&&!_quickDriveReopenPending);
        Check("fresh restore keeps actual source runtime healthy",()=>_nativeSession is{Suspended:false}&&
            _gslHost is{Available:true,NativeDriverCallsRefused:0}&&_gslHost.VmErrors.Count==0);
        Step("capture fresh ordinary restored world",()=>_shellPendingCapture="quickdrive-placement-fresh-restored",
            ()=>_shellPendingCapture is null);
        Check("fresh restore leaves exact input save unchanged",()=>inputHash==
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ShellSavePath))));
    }
}
